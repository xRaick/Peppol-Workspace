using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;

namespace Peppol.Tests;
internal static class Entry
{
    private static int passed;
    private static readonly List<string> checkNames=[];
    private static string workspace="";
    public static async Task<int> Main(string[] args)
    {
        workspace=Path.GetFullPath(args.Length>0?args[0]:"work/test-results");Directory.CreateDirectory(workspace);
        try
        {
            await DashboardChecks.Run(workspace,ApiTest);await FeatureChecks.Run(workspace,ApiTest);await LogChecks.Run(workspace,ApiTest);await DigitealAccessChecks.Run(workspace,ApiTest);await WebhookResponseChecks.Run(workspace,ApiTest);await CompanyManagementChecks.Run(workspace,ApiTest);await PresentationChecks.Run(workspace,ApiTest);await DownloadChecks.Run(workspace,ApiTest);await ReceivedAttachmentChecks.Run(workspace,ApiTest);await InvoicePdfChecks.Run(workspace,ApiTest);await InboxNotificationChecks.Run(workspace,ApiTest);await InboxProcessingChecks.Run(workspace,ApiTest);await DeletionChecks.Run(workspace,ApiTest);await SimulationChecks.Run(workspace,ApiTest);await SecurityFixChecks.Run(workspace,ApiTest);await FallbackReviewChecks.Run(workspace,ApiTest);await PeppolPdfChecks.Run(workspace,args.Length>=3?args[1]:"",args.Length>=3?args[2]:"",ApiTest);
            Test("test API exact host",()=>Safety.CheckDestination(new Uri("https://api-test.digiteal.eu/api/v1/peppol"),DeliveryEnvironment.Test,false));
            Reject("production locked",()=>Safety.Api(DeliveryEnvironment.Live,false));
            foreach(var uri in new[]{"https://api-prod.digiteal.eu/api/v1/","http://api-test.digiteal.eu/","https://api-test.digiteal.eu.attacker.example/","https://api-test.digiteal.eu:8443/","https://user@api-test.digiteal.eu/"})Reject("blocked destination "+uri,()=>Safety.CheckDestination(new Uri(uri),DeliveryEnvironment.Test,false));
            Test("test mailbox overrides external customer",()=>Equal("test@company.example",Safety.EmailRecipient(DeliveryEnvironment.Test,"customer@external.example","test@company.example")));
            Reject("test mailbox required",()=>Safety.EmailRecipient(DeliveryEnvironment.Test,"customer@external.example",""));
            Reject("email header injection",()=>Safety.EmailRecipient(DeliveryEnvironment.Test,"","test@company.example\r\nBcc: external@example.com"));
            Test("bare 404 is inconclusive",()=>Equal("Error",Safety.LookupOutcome(404,"{}")));
            Test("temporary outage is not absence",()=>Equal("Error",Safety.LookupOutcome(424,"{\"status\":\"RECIPIENT_SMP_UNAVAILABLE\"}")));
            Test("message text cannot spoof absence",()=>Equal("Error",Safety.LookupOutcome(404,"{\"message\":\"RECIPIENT_NOT_IN_PEPPOL\"}")));
            Test("explicit absent result",()=>Equal("Missing",Safety.LookupOutcome(400,"{\"status\":\"RECIPIENT_NOT_IN_PEPPOL\"}")));
            Test("B2G email fallback blocked",()=>True(!Safety.CanFallback(new StoredDocument{State=DocumentState.RecipientMissing,RequiresPeppol=true})));
            Test("unknown outcome email fallback blocked",()=>True(!Safety.CanFallback(new StoredDocument{State=DocumentState.OutcomeUnknown})));
            var original=Encoding.UTF8.GetBytes(Fixture);var preserved=Archive.Hash(original);
            Test("read UBL references",()=>{var d=new StoredDocument();Ubl.Read(original,d);Equal("REF-42",d.BuyerReference);Equal("PO-101",d.OrderReference);Equal("9938:LU99999999",d.Recipient);});
            Test("test copy preserves original and supplier",()=>{var copy=Ubl.TestCopy(original,"Company","Street 1","Luxembourg","1234",TestFactory.Participant,"LU","LU00000101");var d=new StoredDocument();Ubl.Read(copy,d);Equal(TestFactory.Participant,d.Recipient);Equal(TestFactory.Participant,d.Sender);Equal(preserved,Archive.Hash(original));True(Archive.Hash(copy)!=preserved);});
            await ApiTest("unconfigured installs have no trusted test recipient or notification address",async()=>
            {
                using var db=new Database(new DbContextOptionsBuilder<Database>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
                var startup=new ConfigurationBuilder().AddJsonFile(Path.GetFullPath("src/Peppol.Server/appsettings.json")).Build();
                var settings=new Configuration(db,startup);
                var defaults=await settings.Public();
                Equal("",defaults["Company.Identifier"]);
                Equal("",defaults[InboxNotifications.RecipientSetting]);
                Equal("false",defaults["Notifications.InboxEnabled"]);
                True(!settings.LiveUnlocked && settings.Registration==null);
                await settings.Save(new SettingsUpdate(new(){["Company.Identifier"]=TestFactory.Participant,[InboxNotifications.RecipientSetting]=""}),"test");
                Reject("editing company settings cannot enable test delivery",()=>Ubl.RequireTestIdentifier(settings.TestIdentifier));
                await ThrowsAsync<InvalidOperationException>(()=>settings.Save(new SettingsUpdate(new(){["Notifications.InboxEnabled"]="true"}),"test"));
            });
            Reject("missing test participant blocks routing",()=>Ubl.RequireTestIdentifier(""));
            Reject("malformed test participant blocks routing",()=>Ubl.RequireTestIdentifier("9938:abc/extra"));
            Reject("test copy rejects mismatched supplier",()=>Ubl.TestCopy(original,"Company","Street","Town","1234","0088:1234567890123","DE","DE000000000"));
            Test("test routing uses configured scheme and country independently of VAT",()=>
            {
                var xml=Ubl.Parse(File.ReadAllBytes("samples/TEST-Invoice.xml"));
                var supplier=xml.Root!.Element(Ubl.Cac+"AccountingSupplierParty")!.Element(Ubl.Cac+"Party")!.Element(Ubl.Cbc+"EndpointID")!;
                supplier.SetAttributeValue("schemeID","0088");supplier.Value="1234567890123";
                var copy=Ubl.TestCopy(Encoding.UTF8.GetBytes(xml.ToString()),"Company","Street","Town","1234","0088:1234567890123","DE","DE000000000");
                var buyer=Ubl.Parse(copy).Root!.Element(Ubl.Cac+"AccountingCustomerParty")!;
                Equal("0088:1234567890123",InvoiceReader.Read(copy).Customer.Identifier);
                Equal("DE",buyer.Descendants(Ubl.Cbc+"IdentificationCode").Single().Value);
                Equal("DE000000000",buyer.Descendants(Ubl.Cbc+"CompanyID").Single().Value);
            });
            Reject("XXE blocked",()=>Ubl.Parse(Encoding.UTF8.GetBytes("<!DOCTYPE x [<!ENTITY xxe SYSTEM 'file:///C:/Windows/win.ini'>]><Invoice>&xxe;</Invoice>")));
            Reject("non UBL blocked",()=>Ubl.Read(Encoding.UTF8.GetBytes("<Invoice><ID>x</ID></Invoice>"),new StoredDocument()));
            Reject("signed test rewrite blocked",()=>Ubl.TestCopy(Encoding.UTF8.GetBytes(Fixture.Replace("<cbc:ID>TEST-1</cbc:ID>","<cbc:ID>TEST-1</cbc:ID><Signature/>")),"Company","Street","City","1234",TestFactory.Participant,"LU","LU00000101"));
            Test("SQL migration discovery and script generation",()=>{using var sql=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=not-connected;Database=Peppol;Integrated Security=true").Options);var migrator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(sql);var script=migrator.GenerateScript();True(script.Contains("AuditAppendOnly"));True(script.Contains("BusinessStatus"));True(script.Contains("__EFMigrationsHistory"));});
            await XmlCorrectionChecks.Run(workspace,args.Length>=3?args[1]:"",args.Length>=3?args[2]:"",ApiTest);
            await PartnerInvoiceEmailChecks.Run(workspace,ApiTest);
            using var factory=new TestFactory(workspace,args.Length>=3?args[1]:"",args.Length>=3?args[2]:"");using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
            await ApiTest("Windows user role",async()=>{var response=await client.GetAsync("/api/session");Equal(HttpStatusCode.OK,response.StatusCode);var body=await response.Content.ReadAsStringAsync();True(body.Contains("Test\\\\User"));});
            await ApiTest("normal user cannot read admin settings",async()=>Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/admin/settings")).StatusCode));
            await ApiTest("normal user cannot alter admin settings",async()=>Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Environment","Live"}}))).StatusCode));
            await ApiTest("anti-forgery client header required",async()=>{using var other=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});Equal(HttpStatusCode.Forbidden,(await other.PostAsJsonAsync("/api/documents",new{})).StatusCode);});
            await ApiTest("anonymous document archive blocked",async()=>{using var other=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});other.DefaultRequestHeaders.Add("X-Test-Anonymous","true");Equal(HttpStatusCode.Unauthorized,(await other.GetAsync("/api/documents")).StatusCode);});
            Guid id=Guid.Empty;
            await ApiTest("invalid originals archived before validation",async()=>
            {
                using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent("<invalid>"u8.ToArray()),"files","invalid.xml");var response=await client.PostAsync("/api/documents",form);Equal(HttpStatusCode.OK,response.StatusCode);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());id=json.RootElement[0].GetProperty("id").GetGuid();
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var doc=await db.Documents.FindAsync(id);True(doc!=null);Equal(1,await db.Artifacts.CountAsync(x=>x.DocumentId==id));Equal(1,await db.Jobs.CountAsync(x=>x.ReferenceId==id));await scope.ServiceProvider.GetRequiredService<Documents>().Prepare(doc!);Equal(DocumentState.Invalid,doc!.State);
            });
            await ApiTest("duplicate import returns original record",async()=>{using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent("<invalid>"u8.ToArray()),"files","again.xml");var response=await client.PostAsync("/api/documents",form);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());True(json.RootElement[0].GetProperty("duplicate").GetBoolean());Equal(id,json.RootElement[0].GetProperty("id").GetGuid());});
            await ApiTest("invalid document sending blocked",async()=>Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync($"/api/documents/{id}/send",new SendApproval(true))).StatusCode));
            await ApiTest("evidence zip verifies archived file",async()=>{var response=await client.GetAsync($"/api/documents/{id}/evidence");Equal(HttpStatusCode.OK,response.StatusCode);using var zip=new ZipArchive(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));True(zip.GetEntry("manifest.json")!=null);True(zip.GetEntry("timeline.txt")!=null);True(zip.Entries.Any(x=>x.FullName.EndsWith("invalid.xml",StringComparison.Ordinal)));});
            await ApiTest("unauthenticated webhook blocked",async()=>Equal(HttpStatusCode.Unauthorized,(await client.PostAsJsonAsync("/webhooks/test",new{changeType="PEPPOL_DOCUMENT_RECEIVED"})).StatusCode));
            client.DefaultRequestHeaders.Add("Authorization","Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("provider:a-long-test-webhook-password")));
            await ApiTest("authenticated webhook durably queued and deduplicated",async()=>{var payload=new{changeType="PEPPOL_SEND_PROCESSING_OUTCOME",operationId=Guid.NewGuid().ToString(),status="OK"};Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/webhooks/test",payload)).StatusCode);Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/webhooks/test",payload)).StatusCode);using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Equal(1,await db.Inbox.CountAsync());Equal(1,await db.Jobs.CountAsync(x=>x.Kind=="Webhook"));});
            await ApiTest("live webhook blocked by server gate",async()=>Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/webhooks/live",new{changeType="PEPPOL_DOCUMENT_RECEIVED"})).StatusCode));
            client.DefaultRequestHeaders.Add("X-Test-Admin","true");
            await ApiTest("admin can read settings without secrets",async()=>{var response=await client.GetAsync("/api/admin/settings");Equal(HttpStatusCode.OK,response.StatusCode);True(!(await response.Content.ReadAsStringAsync()).Contains("a-long-test-webhook-password"));});
            await ApiTest("admin cannot bypass live deployment gate",async()=>Equal(HttpStatusCode.BadRequest,(await client.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Environment","Live"}},true))).StatusCode));
            await ApiTest("app audit append-only enforcement",async()=>{using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var audit=await db.Events.FirstAsync();audit.Details="tampered";await ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());});
            await ApiTest("archive detects altered file",async()=>{using var scope=factory.Services.CreateScope();var archive=scope.ServiceProvider.GetRequiredService<Archive>();var db=scope.ServiceProvider.GetRequiredService<Database>();var file=await db.Artifacts.FirstAsync(x=>x.DocumentId==id);var path=archive.Resolve(file.Key);var saved=await File.ReadAllBytesAsync(path);await File.WriteAllTextAsync(path,"tampered");await ThrowsAsync<InvalidDataException>(()=>archive.Read(file));await File.WriteAllBytesAsync(path,saved);});
            await ApiTest("PDF rendering produces readable document",async()=>{var d=new StoredDocument{Number="TEST-PDF",Preview="Test invoice\nÉpreuve française · Prüfung\n100.00 EUR",Environment=DeliveryEnvironment.Test};var bytes=InvoicePdf.Render(File.ReadAllBytes("samples/TEST-Invoice.xml"),d.Environment);True(bytes.AsSpan().StartsWith("%PDF-"u8));await File.WriteAllBytesAsync(Path.Combine(workspace,"rendering.pdf"),bytes);});
            if(args.Length>=3)
            {
                var setup=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Validation:Java",args[1]},{"Validation:Jar",args[2]}}).Build();var validator=new Validation(setup);
                await ApiTest("real PHIVE rejects missing business data",async()=>{var report=await validator.Run(original);True(!report.Valid);True(report.Issues.Count>0);True(report.RuleVersion.Contains("3.0.21"));});
                if(args.Length>=4)
                {
                    var sample=await File.ReadAllBytesAsync(args[3]);
                    await ApiTest("real PHIVE accepts valid invoice",async()=>{var report=await validator.Run(sample);if(!report.Valid)throw new Exception(JsonSerializer.Serialize(report));});
                    var credit=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(sample).Replace("InvoicedQuantity","CreditedQuantity").Replace("Invoice","CreditNote").Replace("<cbc:DueDate>2026-11-21</cbc:DueDate>","").Replace("<cbc:CreditNoteTypeCode>380</cbc:CreditNoteTypeCode>","<cbc:CreditNoteTypeCode>381</cbc:CreditNoteTypeCode>"));
                    await ApiTest("real PHIVE accepts valid credit note",async()=>{var report=await validator.Run(credit);if(!report.Valid)throw new Exception(JsonSerializer.Serialize(report));});
                    await File.WriteAllBytesAsync(Path.Combine(workspace,"TEST-CreditNote.xml"),credit);
                    var network=factory.Services.GetRequiredService<FakeNetwork>();Guid sentId=Guid.Empty;Guid attemptId=Guid.Empty;var operation=Guid.NewGuid();
                    await ApiTest("valid upload and real test-copy validation",async()=>
                    {
                        using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(sample),"files","test.xml");var response=await client.PostAsync("/api/documents",form);Equal(HttpStatusCode.OK,response.StatusCode);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());sentId=json.RootElement[0].GetProperty("id").GetGuid();
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x=>x.Kind=="Validate"&&x.ReferenceId==sentId));Equal(DocumentState.Ready,(await db.Documents.FindAsync(sentId))!.State);
                    });
                    await ApiTest("send approval bound to test recipient and durable attempt",async()=>
                    {
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(sentId))!;
                        network.Reply(200,JsonSerializer.Serialize(new[]{new{peppolIdentifier=TestFactory.Participant,documentTypes=new[]{new{documentTypeIdentifier="busdox-docid-qns::"+d.DocumentType,processIdentifier="cenbii-procid-ubl::"+d.Process}}}}));
                        Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync($"/api/documents/{sentId}/send",new SendApproval(true))).StatusCode);
                        db.ChangeTracker.Clear();var attempt=await db.Attempts.SingleAsync(x=>x.DocumentId==sentId);attemptId=attempt.Id;network.Reply(200,JsonSerializer.Serialize(new{status="OK",operationId=operation}));
                        await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x=>x.ReferenceId==attemptId));Equal(DocumentState.Submitted,(await db.Documents.FindAsync(sentId))!.State);True(network.Requests.All(x=>x.Host=="api-test.digiteal.eu"));True(network.LastBody.Contains("LU00000101"));
                    });
                    await ApiTest("duplicate send approval blocked",async()=>Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync($"/api/documents/{sentId}/send",new SendApproval(true))).StatusCode));
                    async Task ProcessNotification(object payload)
                    {
                        var before=DateTimeOffset.UtcNow;Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync("/webhooks/test",payload)).StatusCode);
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var inbox=await db.Inbox.Where(x=>x.ReceivedUtc>=before).OrderByDescending(x=>x.ReceivedUtc).FirstAsync();await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x=>x.ReferenceId==inbox.Id));
                    }
                    await ApiTest("asynchronous delivery callback reconciles attempt",async()=>
                    {
                        await ProcessNotification(new{changeType="PEPPOL_SEND_PROCESSING_OUTCOME",operationId=operation,integratorDocumentId=attemptId,status="OK",peppolInstanceIdentifier=Guid.NewGuid()});using var scope=factory.Services.CreateScope();Equal(DocumentState.Delivered,(await scope.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(sentId))!.State);
                    });
                    await ApiTest("late rejection cannot erase delivery evidence",async()=>
                    {
                        await ProcessNotification(new{changeType="PEPPOL_SEND_PROCESSING_OUTCOME",operationId=operation,integratorDocumentId=attemptId,status="TECHNICAL_ERROR"});using var scope=factory.Services.CreateScope();Equal(DocumentState.Delivered,(await scope.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(sentId))!.State);
                    });
                    await ApiTest("business acceptance tracked separately from delivery",async()=>
                    {
                        var receipt="<ApplicationResponse xmlns:cac=\"urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2\" xmlns:cbc=\"urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2\"><cac:DocumentResponse><cac:Response><cbc:ResponseCode>AP</cbc:ResponseCode></cac:Response></cac:DocumentResponse></ApplicationResponse>";
                        await ProcessNotification(new{changeType="PEPPOL_INVOICE_RESPONSE_RECEIVED",operationId=operation,integratorDocumentId=attemptId,peppolFileContent=Convert.ToBase64String(Encoding.UTF8.GetBytes(receipt))});using var scope=factory.Services.CreateScope();var d=(await scope.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(sentId))!;Equal(DocumentState.Delivered,d.State);Equal("BusinessAccepted",d.BusinessStatus);
                    });
                    await ApiTest("incoming document processed with desktop absent",async()=>
                    {
                        await ProcessNotification(new{changeType="PEPPOL_INVOICE_RECEIVED",recipientPeppolIdentifier=TestFactory.Participant,peppolFileContent=Convert.ToBase64String(sample)});using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var incoming=await db.Documents.SingleAsync(x=>x.Direction=="Incoming");Equal(DocumentState.Received,incoming.State);True(await db.Artifacts.AnyAsync(x=>x.DocumentId==incoming.Id&&x.Kind=="ReceivedEnvelope"));
                    });
                    await ApiTest("provider redirect refused without following",async()=>{network.Reply(302,"");using var scope=factory.Services.CreateScope();await ThrowsAsync<InvalidOperationException>(()=>scope.ServiceProvider.GetRequiredService<Digiteal>().Request(DeliveryEnvironment.Test,HttpMethod.Get,"peppol/registered-participants"));});
                    await ApiTest("uncertain submission never automatically resends",async()=>
                    {
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var archive=scope.ServiceProvider.GetRequiredService<Archive>();var d=new StoredDocument{Environment=DeliveryEnvironment.Test,OriginalHash=Guid.NewGuid().ToString("N"),State=DocumentState.Queued};Ubl.Read(sample,d);db.Documents.Add(d);await archive.Add(d,"transmission.xml","Transmission",sample);var a=new SendAttempt{DocumentId=d.Id,Environment=d.Environment,ActiveKey=d.Id.ToString("N")};db.Attempts.Add(a);var job=new WorkItem{Kind="Send",Environment=d.Environment,ReferenceId=a.Id};db.Jobs.Add(job);await db.SaveChangesAsync();
                        var processor=scope.ServiceProvider.GetRequiredService<Processing>();await processor.Run(job);Equal(DocumentState.OutcomeUnknown,d.State);var calls=network.Requests.Count;await processor.Run(job);Equal(calls,network.Requests.Count);
                    });
                    await ApiTest("late delivery cancels a pending resend",async()=>
                    {
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var a=await db.Attempts.SingleAsync(x=>x.Status=="OutcomeUnknown");var d=(await db.Documents.FindAsync(a.DocumentId))!;a.Status="Queued";d.State=DocumentState.Delivered;await db.SaveChangesAsync();var before=network.Requests.Count;await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x=>x.ReferenceId==a.Id));Equal(before,network.Requests.Count);Equal("Cancelled",a.Status);
                    });
                    Guid emailDocument=Guid.Empty;
                    await ApiTest("fallback draft includes mandatory test UBL without an automatically generated PDF",async()=>
                    {
                        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{Environment=DeliveryEnvironment.Test,OriginalHash=Guid.NewGuid().ToString("N"),State=DocumentState.RecipientMissing};Ubl.Read(sample,d);emailDocument=d.Id;db.Documents.Add(d);var archive=scope.ServiceProvider.GetRequiredService<Archive>();await archive.Add(d,"original.xml","Original",sample);await archive.Add(d,"test.xml","Transmission",sample);await archive.Add(d,"rendering.pdf","Rendering",InvoicePdf.Render(sample,d.Environment));await db.SaveChangesAsync();var response=await client.GetAsync($"/api/documents/{d.Id}/email");Equal(HttpStatusCode.OK,response.StatusCode);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());Equal("test@company.example",json.RootElement.GetProperty("to").GetString());Equal(1,json.RootElement.GetProperty("attachments").GetArrayLength());
                    });
                    await ApiTest("external test email approval rejected",async()=>Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync($"/api/documents/{emailDocument}/email",new EmailApproval("customer@external.example","Test","Test",true))).StatusCode));
                    await ApiTest("approved test email durably queued",async()=>{Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync($"/api/documents/{emailDocument}/email",new EmailApproval("test@company.example","Test","Test",true,ConfirmedWithoutPdf:true))).StatusCode);using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Equal(DocumentState.EmailQueued,(await db.Documents.FindAsync(emailDocument))!.State);True(await db.Attempts.AnyAsync(x=>x.DocumentId==emailDocument&&x.Channel=="Email"));});
                }
            }
            await ApiTest("live setup preserves blank password fields and encrypts secrets",async()=>
            {
                using var db=new Database(new DbContextOptionsBuilder<Database>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
                var startup=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Safety:AllowLive","true"},{"DOTNET_ENVIRONMENT","Production"},{"ASPNETCORE_ENVIRONMENT","Production"}}).Build();var settings=new Peppol.Infrastructure.Configuration(db,startup);
                await settings.Save(new SettingsUpdate(new(){{"Live.Username","test-user"},{"Live.Password","fake-api-password"},{"Live.WebhookUsername","callback"},{"Live.WebhookPassword","fake-long-webhook-password"},{"Company.Identifier",TestFactory.Participant},{"Webhook.PublicBaseUrl","https://callback.example.com"}}),"test-admin");
                True((await db.Settings.FindAsync("Live.Password"))!.Value.StartsWith("dpapi:"));await settings.Save(new SettingsUpdate(new(){{"Environment","Live"},{"Live.Enabled","true"},{"Live.Password",""},{"Live.WebhookPassword",""}},true),"test-admin");Equal(DeliveryEnvironment.Live,await settings.Current());Equal("fake-api-password",await settings.Get("Live.Password"));True(!(await db.Events.ToListAsync()).Any(x=>x.Details.Contains("fake-api-password")));
            });
            Console.WriteLine($"PASS: {passed} checks. SQL Server locking/migrations and live Digiteal round-trip require deployment acceptance.");
            await File.WriteAllTextAsync(Path.Combine(workspace,"VALIDATION-REPORT.md"),$"# Validation report\n\nExecuted {DateTimeOffset.UtcNow:O}.\n\n**{passed} automated checks passed.**\n\nThe server integration checks use an isolated in-memory database, test authentication, and an intercepted HTTP transport. PHIVE schema/business-rule validation and PDF generation run against their real libraries. No Digiteal or SMTP delivery occurred.\n\n"+string.Join("\n",checkNames.Select(x=>"- PASS: "+x))+"\n\n## Deployment acceptance still required\n\n- SQL Server migration execution, unique constraints and concurrent worker/send locking.\n- Real IIS/Active Directory Windows sign-in and authorization.\n- Exchange/SMTP TLS submission and nondelivery handling.\n- Public reverse-proxy TLS and Digiteal webhook reachability.\n- Digiteal Test participant registration and actual invoice/credit-note send/receive round trips.\n- Temporary download expiry and renewal against approved provider storage.\n- Backup restoration on company infrastructure.\n- Employee usability, keyboard access and display scaling.\n");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine($"FAIL after {passed} checks: {ex}");return 1;}
    }
    private static void Test(string name,Action test){test();passed++;checkNames.Add(name);Console.WriteLine("PASS "+name);}
    private static void Reject(string name,Action test){try{test();}catch{passed++;checkNames.Add(name);Console.WriteLine("PASS "+name);return;}throw new Exception("Expected rejection: "+name);}
    private static async Task ApiTest(string name,Func<Task> test){await test();passed++;checkNames.Add(name);Console.WriteLine("PASS "+name);}
    private static void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}; actual {actual}");}
    private static void True(bool value){if(!value)throw new Exception("Assertion failed");}
    private static async Task ThrowsAsync<T>(Func<Task> task)where T:Exception{try{await task();}catch(T){return;}throw new Exception("Expected "+typeof(T).Name);}
    private const string Fixture="""
<?xml version="1.0" encoding="UTF-8"?><Invoice xmlns="urn:oasis:names:specification:ubl:schema:xsd:Invoice-2" xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2" xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"><cbc:CustomizationID>urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0</cbc:CustomizationID><cbc:ProfileID>urn:fdc:peppol.eu:2017:poacc:billing:01:1.0</cbc:ProfileID><cbc:ID>TEST-1</cbc:ID><cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode><cbc:BuyerReference>REF-42</cbc:BuyerReference><cac:OrderReference><cbc:ID>PO-101</cbc:ID></cac:OrderReference><cac:AccountingSupplierParty><cac:Party><cbc:EndpointID schemeID="9938">LU00000101</cbc:EndpointID></cac:Party></cac:AccountingSupplierParty><cac:AccountingCustomerParty><cac:Party><cbc:EndpointID schemeID="9938">LU99999999</cbc:EndpointID><cac:PartyLegalEntity><cbc:RegistrationName>Customer</cbc:RegistrationName></cac:PartyLegalEntity></cac:Party></cac:AccountingCustomerParty><cac:LegalMonetaryTotal><cbc:PayableAmount currencyID="EUR">100.00</cbc:PayableAmount></cac:LegalMonetaryTotal></Invoice>
""";
}
internal sealed class TestFactory(string root,string java,string jar,ISmtpSessionFactory? smtp=null,bool allowLive=false):WebApplicationFactory<global::Program>
{
    internal const string Participant = "9938:LU00000101";
    internal const string InboxAddress = "invoices@example.invalid";
    private readonly string name=Guid.NewGuid().ToString();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(Path.GetFullPath("src/Peppol.Server"));builder.UseEnvironment("Testing");builder.ConfigureAppConfiguration((_,config)=>config.AddInMemoryCollection(new Dictionary<string,string?>{{"Safety:AllowLive","false"},
            {"Safety:TestIdentifier",Participant},{"Safety:TestVatNumber","LU00000101"},
            {"Corrections:Identifier",Participant},{"Corrections:SupplierName","Example Supplier"},{"Corrections:RegistrationNumber","B00042"},
            {"Setup:Company.Identifier",Participant},{"Setup:Company.CountryCode","LU"},
            {"Setup:Notifications.InboxEnabled","true"},{"Setup:Notifications.Recipient",InboxAddress},
            {"Archive:Root",Path.Combine(root,"archive")},{"Setup:Access.AdminGroup","TestAdmins"},{"Setup:Access.UserGroup","TestUsers"},{"Setup:Test.WebhookUsername","provider"},{"Setup:Test.WebhookPassword","a-long-test-webhook-password"},{"Setup:Test.Username","provider"},{"Setup:Test.Password","test-only"},{"Setup:Smtp.TestMailbox","test@company.example"},{"Setup:Company.Name","Test Company"},{"Setup:Company.Street","Street 1"},{"Setup:Company.City","Luxembourg"},{"Setup:Company.PostalCode","1234"},{"Validation:Java",java},{"Validation:Jar",jar}}));
        builder.ConfigureServices(services=>
        {

            if(smtp!=null){services.RemoveAll<ISmtpSessionFactory>();services.AddSingleton(smtp);}
            foreach(var descriptor in services.Where(x=>x.ServiceType==typeof(DbContextOptions<Database>)||x.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration")==true).ToArray())services.Remove(descriptor);
            services.AddDbContext<Database>(o=>o.UseInMemoryDatabase(name));
            services.RemoveAll<HttpMessageHandler>();services.AddSingleton<FakeNetwork>();services.AddSingleton<HttpMessageHandler>(sp=>sp.GetRequiredService<FakeNetwork>());
            services.AddAuthentication("Tests").AddScheme<AuthenticationSchemeOptions,TestAuthentication>("Tests",_=>{});
            services.RemoveAll<IAuthenticationSchemeProvider>();services.AddSingleton<IAuthenticationSchemeProvider,TestSchemeProvider>();
        });
        if(allowLive)builder.ConfigureAppConfiguration((_,config)=>config.AddInMemoryCollection(new Dictionary<string,string?>{{"Safety:AllowLive","true"},{"Setup:Live.Enabled","true"},{"ASPNETCORE_ENVIRONMENT","Testing"},{"DOTNET_ENVIRONMENT","Testing"}}));
    }
}
internal sealed class FakeNetwork:HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> replies=new();public List<Uri> Requests{get;}=[];public List<string?> Authorizations{get;}=[];public string LastBody{get;private set;}="";public HttpMethod? LastMethod{get;private set;}public string? LastAuthorization{get;private set;}
    public void Reply(int code,string body)=>replies.Enqueue(new HttpResponseMessage((HttpStatusCode)code){Content=new StringContent(body)});
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){Requests.Add(request.RequestUri!);LastMethod=request.Method;LastAuthorization=request.Headers.Authorization?.Parameter;Authorizations.Add(LastAuthorization);LastBody=request.Content==null?"":await request.Content.ReadAsStringAsync(token);if(replies.Count==0)throw new HttpRequestException("Unexpected provider call; no network access is allowed in tests.");return replies.Dequeue();}
}
internal sealed class TestSchemeProvider(IOptions<AuthenticationOptions> options):AuthenticationSchemeProvider(options)
{
    public override Task<IEnumerable<AuthenticationScheme>> GetRequestHandlerSchemesAsync()=>Task.FromResult(Enumerable.Empty<AuthenticationScheme>());
}
internal sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder):AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if(Request.Headers.ContainsKey("X-Test-Anonymous"))return Task.FromResult(AuthenticateResult.NoResult());
        var claims=new[]{new Claim(ClaimTypes.Name,"Test\\User"),new Claim(ClaimTypes.Role,Request.Headers.ContainsKey("X-Test-Admin")?"TestAdmins":"TestUsers")};
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims,Scheme.Name)),Scheme.Name)));
    }
}
