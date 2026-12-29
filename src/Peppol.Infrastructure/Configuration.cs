using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class Configuration(Database db,IConfiguration startup)
{
    // Test routing is fixed by the deployment, independent of editable company settings.
    public string TestIdentifier => Ubl.RequireTestIdentifier(startup["Safety:TestIdentifier"]?.Trim());
    public string TestVatNumber => startup["Safety:TestVatNumber"]?.Trim() ?? "";
    public RegistrationProfile? Registration => startup["Corrections:RegistrationNumber"]?.Trim() is { Length: > 0 } number
        ? new RegistrationProfile(startup["Corrections:Identifier"]?.Trim() ?? "", startup["Corrections:SupplierName"]?.Trim() ?? "", number)
        : null;
    public bool LiveUnlocked => startup.GetValue<bool>("Safety:AllowLive") && !string.Equals(startup["DOTNET_ENVIRONMENT"],"Development",StringComparison.OrdinalIgnoreCase) && !string.Equals(startup["ASPNETCORE_ENVIRONMENT"],"Development",StringComparison.OrdinalIgnoreCase);
    public string ArchiveRoot => Path.GetFullPath(startup["Archive:Root"]??Path.Combine(AppContext.BaseDirectory,"archive"));
    public TimeSpan DownloadTotalTimeout=>TimeSpan.FromSeconds(Math.Clamp(startup.GetValue("Downloads:TotalTimeoutSeconds",180),1,600));
    public TimeSpan DownloadIdleTimeout=>TimeSpan.FromSeconds(Math.Clamp(startup.GetValue("Downloads:IdleTimeoutSeconds",30),1,60));
    public async Task<string> Get(string key,string fallback="")
    {
        var value=await db.Settings.AsNoTracking().Where(x=>x.Key==key).Select(x=>x.Value).SingleOrDefaultAsync()??startup[$"Setup:{key}"]??fallback;
        if(value.StartsWith("dpapi:",StringComparison.Ordinal))return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value[6..]),null,DataProtectionScope.LocalMachine));
        return value;
    }
    public async Task<DeliveryEnvironment> Current() {var e=await Get("Environment","Test");return e=="Live"&&LiveUnlocked&&await Get("Live.Enabled")=="true"?DeliveryEnvironment.Live:DeliveryEnvironment.Test;}
    public static bool Secret(string key)=>key.EndsWith("Password",StringComparison.Ordinal)||key.EndsWith("Secret",StringComparison.Ordinal);
    public async Task Save(SettingsUpdate update,string actor)
    {
        if(update.Values.TryGetValue("Test.SimulateRecipientMissing",out var simulate)&&simulate is not("true" or "false"))throw new InvalidOperationException("Invalid simulation switch.");
        var targetEnvironment=update.Values.GetValueOrDefault("Environment")??(await Current()).ToString();
        var simulationValue=update.Values.GetValueOrDefault("Test.SimulateRecipientMissing")??await Get("Test.SimulateRecipientMissing","false");
        if(targetEnvironment=="Live"&&simulationValue=="true")throw new InvalidOperationException("SimulationTestOnly");
        var previousSimulation=await Get("Test.SimulateRecipientMissing","false");
        var allowed=new HashSet<string>(StringComparer.Ordinal){"Environment","Company.Name","Company.Street","Company.City","Company.PostalCode","Company.Identifier","Company.CountryCode","Company.ContactFirstName","Company.ContactLastName","Company.ContactEmail","Company.ContactPhone","Company.ContactLanguage","Company.Website","Company.AdditionalInfo","Test.SimulateRecipientMissing","Test.Username","Test.Password","Live.Username","Live.Password","Test.WebhookUsername","Test.WebhookPassword","Live.WebhookUsername","Live.WebhookPassword","Smtp.Host","Smtp.Port","Smtp.Username","Smtp.Password","Smtp.From","Smtp.TestMailbox","Webhook.PublicBaseUrl","Live.Enabled","Retention.Description","Notifications.InboxEnabled","Notifications.Language",InboxNotifications.RecipientSetting};
        if(update.Values.Keys.Any(x=>!allowed.Contains(x)))throw new InvalidOperationException("Unknown configuration key.");
        if(update.Values.TryGetValue("Notifications.InboxEnabled",out var notificationsEnabled)&&notificationsEnabled is not("true" or "false"))throw new InvalidOperationException("Invalid inbox notification switch.");
        if(update.Values.TryGetValue("Notifications.Language",out var notificationLanguage)&&notificationLanguage is not("de" or "fr" or "en"))throw new InvalidOperationException("Invalid inbox notification language.");
        var notificationsOn = (update.Values.GetValueOrDefault("Notifications.InboxEnabled") ?? await Get("Notifications.InboxEnabled","false")) == "true";
        var notificationRecipient = update.Values.GetValueOrDefault(InboxNotifications.RecipientSetting) ?? await Get(InboxNotifications.RecipientSetting);
        notificationRecipient = notificationsOn || !string.IsNullOrWhiteSpace(notificationRecipient)
            ? InboxNotifications.Normalize(notificationRecipient) : "";
        if(update.Values.TryGetValue("Environment",out var env)&&env is not ("Test" or "Live"))throw new InvalidOperationException("Invalid environment.");
        var enable=update.Values.GetValueOrDefault("Live.Enabled")=="true"||update.Values.GetValueOrDefault("Environment")=="Live";
        if(enable)
        {
            if(!LiveUnlocked||!update.ConfirmLive)throw new InvalidOperationException("Live is locked. Enable the server deployment gate and explicitly confirm live activation.");
            foreach(var key in new[]{"Live.Username","Live.Password","Live.WebhookUsername","Live.WebhookPassword","Company.Identifier","Webhook.PublicBaseUrl"})
            {
                var supplied=update.Values.GetValueOrDefault(key);var value=string.IsNullOrWhiteSpace(supplied)&&Secret(key)?await Get(key):supplied??await Get(key);
                if(string.IsNullOrWhiteSpace(value))throw new InvalidOperationException($"Missing {key}.");
            }
            if(update.Values.GetValueOrDefault("Environment")=="Live"&&(update.Values.GetValueOrDefault("Live.Enabled")??await Get("Live.Enabled"))!="true")throw new InvalidOperationException("Enable Live before selecting the live environment.");
        }
        foreach(var pair in update.Values)
        {
            if(Secret(pair.Key)&&string.IsNullOrWhiteSpace(pair.Value))continue;
            var entry=await db.Settings.FindAsync(pair.Key);if(entry==null){entry=new AppSetting{Key=pair.Key};db.Settings.Add(entry);}
            entry.Value=Secret(pair.Key)?"dpapi:"+Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(pair.Value),null,DataProtectionScope.LocalMachine)):pair.Key==InboxNotifications.RecipientSetting?notificationRecipient!:pair.Value;
        }
        if(previousSimulation!=simulationValue)db.Audit(null,actor,simulationValue=="true"?"Test recipient simulation enabled":"Test recipient simulation disabled","Local simulated absence only; no provider lookup. SMTP test emails are real and restricted to the saved company test mailbox.",DeliveryEnvironment.Test);
        db.Audit(null,actor,"Settings changed",string.Join(", ",update.Values.Keys));await db.SaveChangesAsync();
    }
    public async Task<Dictionary<string,string>> Public()
    {
        var keys=new[]{"Environment","Company.Name","Company.Street","Company.City","Company.PostalCode","Company.Identifier","Company.CountryCode","Company.ContactFirstName","Company.ContactLastName","Company.ContactEmail","Company.ContactPhone","Company.ContactLanguage","Company.Website","Company.AdditionalInfo","Test.SimulateRecipientMissing","Test.Username","Live.Username","Test.WebhookUsername","Live.WebhookUsername","Smtp.Host","Smtp.Port","Smtp.Username","Smtp.From","Smtp.TestMailbox","Webhook.PublicBaseUrl","Live.Enabled","Retention.Description","Notifications.InboxEnabled","Notifications.Language",InboxNotifications.RecipientSetting};
        var result=new Dictionary<string,string>();foreach(var key in keys)result[key]=await Get(key);result["Environment"]=(await Current()).ToString();result["Server.LiveUnlocked"]=LiveUnlocked.ToString();
        var configured=await db.Settings.AsNoTracking().Where(x=>x.Key=="Test.Password").Select(x=>x.Value).SingleOrDefaultAsync()??startup["Setup:Test.Password"];
        result["Notifications.InboxEnabled"]=await Get("Notifications.InboxEnabled","false");result["Notifications.Language"]=await Get("Notifications.Language","de");result["Test.PasswordConfigured"]=(!string.IsNullOrWhiteSpace(configured)).ToString();return result;
    }
    public async Task EnsureEnvironment(DeliveryEnvironment env)
    {
        _=Safety.Api(env,LiveUnlocked);if(env==DeliveryEnvironment.Live&&await Get("Live.Enabled")!="true")throw new InvalidOperationException("Live has not been enabled.");
    }
    public async Task<bool> RecipientSimulation(DeliveryEnvironment env)=>env==DeliveryEnvironment.Test&&await Get("Test.SimulateRecipientMissing","false")=="true";
}
