using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Desktop;
using Peppol.Infrastructure;

namespace Peppol.Tests;

internal static class PartnerInvoiceEmailChecks
{
    private const string Identifier="9938:LU12340000";
    private const string TestEmail="invoice-test@example.test";
    private const string LiveEmail="invoice-live@example.test";
    private const string ErpEmail="erp-contact@example.test";

    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"partner-invoice-email"),"","",allowLive:true);
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        var test=await Seed(factory,DeliveryEnvironment.Test);
        var live=await Seed(factory,DeliveryEnvironment.Live);
        var policy="/api/admin/partners/policy?identifier="+Uri.EscapeDataString(Identifier);
        var contactRoute="/api/partners/invoice-email?identifier="+Uri.EscapeDataString(Identifier);

        await check("standard users can maintain the partner invoice email without changing delivery policy",async()=>
        {
            using var admin=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
            admin.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
            admin.DefaultRequestHeaders.Add("X-Test-Admin","true");
            using var anonymous=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
            anonymous.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
            anonymous.DefaultRequestHeaders.Add("X-Test-Anonymous","true");
            var change=new PartnerInvoiceEmailUpdate(TestEmail,DeliveryEnvironment.Test);
            Assert((await anonymous.PutAsJsonAsync(contactRoute,change)).StatusCode==HttpStatusCode.Unauthorized);
            Assert((await client.PutAsJsonAsync(policy,new PartnerPolicyUpdate(false,DeliveryEnvironment.Test,TestEmail))).StatusCode==HttpStatusCode.Forbidden);
            foreach(var invalid in new string?[]{null,"One <one@example.test>","one@example.test,two@example.test","one@example.test\r\n"})
                Assert((await client.PutAsJsonAsync(contactRoute,change with{InvoiceEmail=invalid})).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PutAsJsonAsync(contactRoute,change with{Environment=null})).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PutAsJsonAsync(contactRoute,change with{Environment=DeliveryEnvironment.Live})).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PutAsJsonAsync(contactRoute,change with{InvoiceEmail=$" {ErpEmail} "})).IsSuccessStatusCode);
            Assert((await admin.PutAsJsonAsync(policy,new PartnerPolicyUpdate(true,DeliveryEnvironment.Test))).IsSuccessStatusCode);
            Assert((await client.PutAsJsonAsync(contactRoute,new{InvoiceEmail=TestEmail,Environment=DeliveryEnvironment.Test,PeppolOnly=false})).IsSuccessStatusCode);

            var partner=await client.GetFromJsonAsync<PartnerView>("/api/partners/detail?identifier="+Uri.EscapeDataString(Identifier),ApiClient.Json);
            Assert(partner is {PeppolOnly:true,InvoiceEmail:TestEmail});
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            var emailEvents=await db.Events.Where(x=>x.Action=="Partner invoice email changed").ToArrayAsync();
            Assert(emailEvents.Length==2&&emailEvents.All(x=>x.Actor=="Test\\User"&&x.Environment==DeliveryEnvironment.Test));
            Assert(emailEvents.Any(x=>x.Details.Contains(TestEmail,StringComparison.Ordinal)&&x.Details.Contains(ErpEmail,StringComparison.Ordinal)));
            Assert(await db.Events.CountAsync(x=>x.Action=="Partner delivery policy changed")==1);
            Assert((await admin.PutAsJsonAsync(policy,new PartnerPolicyUpdate(false,DeliveryEnvironment.Test))).IsSuccessStatusCode);
        });
        await check("negative recipient status shows the original partner contact while Test locks delivery to the test mailbox",async()=>
        {
            var detail=await client.GetFromJsonAsync<DocumentDetail>($"/api/documents/{test}",ApiClient.Json);
            Assert(detail?.PartnerInvoiceEmail==TestEmail);
            var draft=await client.GetFromJsonAsync<EmailDraft>($"/api/documents/{test}/email",ApiClient.Json);
            Assert(draft?.Document?.StoredInvoiceEmail==TestEmail&&draft.Document.OriginalEmail==ErpEmail&&draft.To=="test@company.example");
        });
        await check("Live uses the maintained invoice email, rejects an outdated review and falls back when the contact is cleared",async()=>
        {
            using(var setup=factory.Services.CreateScope())
            {
                var settingsDb=setup.ServiceProvider.GetRequiredService<Database>();
                settingsDb.Settings.AddRange(new AppSetting{Key="Environment",Value="Live"},new AppSetting{Key="Live.Enabled",Value="true"});
                await settingsDb.SaveChangesAsync();
            }
            Assert((await client.PutAsJsonAsync(contactRoute,new PartnerInvoiceEmailUpdate(LiveEmail,DeliveryEnvironment.Live))).IsSuccessStatusCode);
            var draft=(await client.GetFromJsonAsync<EmailDraft>($"/api/documents/{live}/email",ApiClient.Json))!;
            Assert(draft.To==LiveEmail&&draft.Document?.StoredInvoiceEmail==LiveEmail);
            Assert((await client.PutAsJsonAsync(contactRoute,new PartnerInvoiceEmailUpdate("",DeliveryEnvironment.Live))).IsSuccessStatusCode);
            var approval=new EmailApproval(draft.To,draft.Subject,draft.Body,true,draft.Attachments.Select(file=>file.Id).ToArray(),draft.AttachmentFingerprint,true,LiveEmail);
            var response=await client.PostAsJsonAsync($"/api/documents/{live}/email",approval);
            Assert(response.StatusCode==HttpStatusCode.BadRequest&&(await response.Content.ReadAsStringAsync()).Contains("PartnerInvoiceEmailChanged",StringComparison.Ordinal));
            var refreshed=await client.GetFromJsonAsync<EmailDraft>($"/api/documents/{live}/email",ApiClient.Json);
            Assert(refreshed?.To==ErpEmail&&refreshed.Document?.StoredInvoiceEmail=="");
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();
            Assert(!await db.Attempts.AnyAsync()&&factory.Services.GetRequiredService<FakeNetwork>().Requests.Count==0);
        });
    }

    private static async Task<Guid> Seed(TestFactory factory,DeliveryEnvironment environment)
    {
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<Database>();var archive=scope.ServiceProvider.GetRequiredService<Archive>();
        var xml=Ubl.Parse(File.ReadAllBytes("samples/TEST-Invoice.xml"));
        var customer=xml.Root!.Element(Ubl.Cac+"AccountingCustomerParty")!.Element(Ubl.Cac+"Party")!;
        customer.Element(Ubl.Cbc+"EndpointID")!.Value=Identifier.Split(':')[1];
        customer.Add(new XElement(Ubl.Cac+"Contact",new XElement(Ubl.Cbc+"ElectronicMail",ErpEmail)));
        var bytes=Encoding.UTF8.GetBytes(xml.ToString(SaveOptions.DisableFormatting));
        var document=new StoredDocument{Environment=environment,State=DocumentState.RecipientMissing,OriginalHash=Archive.Hash(bytes)};
        Ubl.Read(bytes,document);db.Documents.Add(document);
        await archive.Add(document,"source.xml","Original",bytes);
        await archive.Add(document,"transmission.xml","Transmission",bytes);
        await db.SaveChangesAsync();return document.Id;
    }

    private static void Assert(bool condition){if(!condition)throw new InvalidOperationException("Partner invoice email verification failed.");}
}
