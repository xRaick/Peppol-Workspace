using Peppol.Contracts;
namespace Peppol.Core;

public static class Safety
{
    public static Uri Api(DeliveryEnvironment environment, bool liveUnlocked)
    {
        if(environment==DeliveryEnvironment.Live&&!liveUnlocked)throw new InvalidOperationException("Live delivery is locked on this installation.");
        return new Uri(environment==DeliveryEnvironment.Test?"https://api-test.digiteal.eu/api/v1/":"https://api-prod.digiteal.eu/api/v1/");
    }
    public static void CheckDestination(Uri uri,DeliveryEnvironment env,bool liveUnlocked)
    {
        var api=Api(env,liveUnlocked);
        if(uri.Scheme!="https"||uri.Host!=api.Host||uri.Port!=443||!string.IsNullOrEmpty(uri.UserInfo))throw new InvalidOperationException("Blocked API destination.");
    }
    public static string EmailRecipient(DeliveryEnvironment env,string requested,string testMailbox)
    {
        var recipient=env==DeliveryEnvironment.Test?testMailbox:requested;
        if(string.IsNullOrWhiteSpace(recipient)||recipient.Contains('\r')||recipient.Contains('\n'))throw new InvalidOperationException("Configure a valid company test mailbox before sending.");
        var parsed=new System.Net.Mail.MailAddress(recipient);
        if(!string.Equals(parsed.Address,recipient,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Enter one email address.");
        return parsed.Address;
    }
    public static bool CanFallback(StoredDocument d)=>d.Direction=="Outgoing"&&!d.RequiresPeppol&&d.State==DocumentState.RecipientMissing;
    public static string LookupOutcome(int status,string body)
    {
        // A bare 404 can mean an incorrect endpoint; only a documented explicit business code permits fallback.
        try
        {
            using var json=System.Text.Json.JsonDocument.Parse(body);
            var code=json.RootElement.ValueKind==System.Text.Json.JsonValueKind.Object&&json.RootElement.TryGetProperty("status",out var value)?value.GetString():null;
            if(code=="RECIPIENT_NOT_IN_PEPPOL")return status is 400 or 404?"Missing":"Error";
        }
        catch(System.Text.Json.JsonException){}
        return status==200?"Found":"Error";
    }
}
