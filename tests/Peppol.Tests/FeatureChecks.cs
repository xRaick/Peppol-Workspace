using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class FeatureChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        var mail=new FakeSmtp();using var factory=new TestFactory(Path.Combine(root,"features"),"","",mail);using var admin=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});admin.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");admin.DefaultRequestHeaders.Add("X-Test-Admin","true");
        using var user=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});user.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        Guid docId=Guid.Empty;const string partner="9938:LU99999999";var now=DateTimeOffset.UtcNow;
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            for(var i=0;i<125;i++){var d=new StoredDocument{Number="OUT-"+i,Party=i==0?"Current name":"Former name",Sender=TestFactory.Participant,Recipient=partner,OriginalHash=Guid.NewGuid().ToString(),State=i<3?DocumentState.Invalid:DocumentState.Ready,CreatedUtc=now.AddMinutes(-i)};db.Documents.Add(d);if(i==4)docId=d.Id;}
            for(var i=0;i<5;i++)db.Documents.Add(new StoredDocument{Number="IN-"+i,Party="Former name",Direction="Incoming",Sender=partner,Recipient=TestFactory.Participant,OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Received,CreatedUtc=now.AddDays(-1)});
            for(var i=0;i<110;i++)db.Documents.Add(new StoredDocument{Number="OTHER-"+i,Party="Same name",Sender=TestFactory.Participant,Recipient="9938:LU"+i.ToString("D8"),OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Delivered});
            db.Documents.Add(new StoredDocument{Number="INVALID",Party="Unparsed",OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Invalid});
            db.Documents.Add(new StoredDocument{Environment=DeliveryEnvironment.Live,Recipient=partner,Sender=TestFactory.Participant,OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Ready});
            foreach(var setting in new Dictionary<string,string>{{"Smtp.Host","mail.company.example"},{"Smtp.Port","587"},{"Smtp.From","sender@company.example"},{"Smtp.Username","user"},{"Smtp.Password","secret-test-value"}})db.Settings.Add(new AppSetting{Key=setting.Key,Value=setting.Value});
            await db.SaveChangesAsync();
        }
        async Task<T> Get<T>(string route){var response=await admin.GetAsync("/api/"+route);if(response.StatusCode!=HttpStatusCode.OK)throw new Exception(await response.Content.ReadAsStringAsync());return (await response.Content.ReadFromJsonAsync<T>(ApiClientOptions))!;}
        await check("partner groups merge incoming and outgoing by original identifier",async()=>{var page=await Get<PartnerPage>("partners?search="+partner);Equal(1,page.TotalCount);var p=page.Items.Single();Equal(125,p.Outgoing);Equal(5,p.Incoming);Equal(122,p.Pending);Equal(3,p.Attention);Equal("Current name",p.Name);True(p.Identifier!=TestFactory.Participant);});
        await check("partner pagination covers all records without merging identical names",async()=>{var a=await Get<PartnerPage>("partners");var b=await Get<PartnerPage>("partners?skip=100");Equal(111,a.TotalCount);Equal(100,a.Items.Count);Equal(11,b.Items.Count);True(a.HasMore&&!b.HasMore);True(!a.Items.Select(x=>x.Identifier).Intersect(b.Items.Select(x=>x.Identifier)).Any());});
        await check("partner role and status filters retain full group totals",async()=>{Equal(1,(await Get<PartnerPage>("partners?role=Both")).TotalCount);Equal(1,(await Get<PartnerPage>("partners?role=Supplier")).TotalCount);Equal(1,(await Get<PartnerPage>("partners?status=Invalid")).TotalCount);});
        await check("exact partner document drilldown matches aggregate counts and filters",async()=>{Equal(130,(await Get<DocumentPage>("documents/page?partner="+partner)).TotalCount);Equal(5,(await Get<DocumentPage>("documents/page?partner="+partner+"&direction=Incoming&status=Received&channel=Peppol")).TotalCount);Equal(3,(await Get<DocumentPage>("documents/page?partner="+partner+"&status=Invalid")).TotalCount);Equal(1,(await Get<DocumentPage>("documents/page?ids="+docId)).TotalCount);Equal(0,(await Get<DocumentPage>("documents/page?ids="+Guid.Empty)).TotalCount);});
        await check("partner policy and email diagnostics enforce administrator permission",async()=>{Equal(HttpStatusCode.Forbidden,(await user.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(true))).StatusCode);Equal(HttpStatusCode.Forbidden,(await user.PostAsJsonAsync("/api/admin/email-tests",new StartEmailTest(Guid.NewGuid()))).StatusCode);Equal(HttpStatusCode.Forbidden,(await user.GetAsync("/api/admin/email-tests/"+Guid.NewGuid())).StatusCode);});
        await check("partner policy blocks fallback and preserves legacy document flags",async()=>
        {
            Equal(HttpStatusCode.OK,(await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(true))).StatusCode);
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(docId))!;d.State=DocumentState.RecipientMissing;await db.SaveChangesAsync();var policies=scope.ServiceProvider.GetRequiredService<Partners>();await Reject(()=>policies.EnsureFallback(d));
            Equal(HttpStatusCode.BadRequest,(await user.GetAsync($"/api/documents/{docId}/email")).StatusCode);
            Equal(HttpStatusCode.OK,(await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(false))).StatusCode);await policies.EnsureFallback(d);d.RequiresPeppol=true;await Reject(()=>policies.EnsureFallback(d));d.RequiresPeppol=false;
        });
        await check("queued email is cancelled if partner becomes Peppol-only",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(docId))!;d.State=DocumentState.EmailQueued;var a=new SendAttempt{DocumentId=d.Id,Channel="Email",ActiveKey=d.Id.ToString(),Payload="{}"};db.Attempts.Add(a);await db.SaveChangesAsync();await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(true));await scope.ServiceProvider.GetRequiredService<Processing>().Run(new WorkItem{Kind="Email",ReferenceId=a.Id});Equal("Cancelled",a.Status);Equal(DocumentState.NeedsAttention,d.State);Equal(0,mail.Sent.Count);
        });
        await check("policy is checked again after SMTP authentication before submission",async()=>
        {
            await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(false));using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(docId))!;d.State=DocumentState.RecipientMissing;var archive=scope.ServiceProvider.GetRequiredService<Archive>();await archive.Add(d,"test.xml","Transmission","test-attachment"u8.ToArray());await archive.Add(d,"test.pdf","Rendering","test-pdf"u8.ToArray());await db.SaveChangesAsync();await scope.ServiceProvider.GetRequiredService<Documents>().QueueEmail(d,new EmailApproval("test@company.example","Diagnostic fixture","Fixture only",true,ConfirmedWithoutPdf:true),"test");
            mail.BeforeSend=async()=>{mail.BeforeSend=null;await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(true));};var job=await db.Jobs.SingleAsync(x=>x.Kind=="Email"&&db.Attempts.Any(a=>a.Id==x.ReferenceId&&a.Status=="Queued"));var count=mail.Sent.Count;await scope.ServiceProvider.GetRequiredService<Processing>().Run(job);Equal(count,mail.Sent.Count);Equal(DocumentState.NeedsAttention,d.State);
        });
        await check("policy and diagnostic actions reject a stale environment",async()=>{Equal(HttpStatusCode.BadRequest,(await admin.PutAsJsonAsync("/api/admin/partners/policy?identifier="+partner,new PartnerPolicyUpdate(false,DeliveryEnvironment.Live))).StatusCode);Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/admin/email-tests",new StartEmailTest(Guid.NewGuid(),DeliveryEnvironment.Live))).StatusCode);});
        async Task<EmailTestView> Start(Guid? id=null){var response=await admin.PostAsJsonAsync("/api/admin/email-tests",new StartEmailTest(id??Guid.NewGuid()));Equal(HttpStatusCode.Accepted,response.StatusCode);return (await response.Content.ReadFromJsonAsync<EmailTestView>(ApiClientOptions))!;}
        async Task<EmailTestView> Process(Guid id){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var job=await db.Jobs.SingleAsync(x=>x.Kind=="SmtpTest"&&x.ReferenceId==id);await scope.ServiceProvider.GetRequiredService<Processing>().Run(job);return await Get<EmailTestView>("admin/email-tests/"+id);}
        await check("SMTP test rejects caller supplied external recipients",async()=>Equal(HttpStatusCode.BadRequest,(await admin.PostAsJsonAsync("/api/admin/email-tests",new{requestId=Guid.NewGuid(),to="external@outside.example"})).StatusCode));
        await check("SMTP diagnostics deduplicate pending requests and submit only to company mailbox",async()=>{var request=Guid.NewGuid();var a=await Start(request);Equal(a.Id,(await Start(request)).Id);Equal(a.Id,(await Start()).Id);var done=await Process(a.Id);Equal("Accepted",done.State);Equal("test@company.example",done.Mailbox);Equal("mail.company.example",done.Host);True(done.MessageId.Length>0);Equal(1,mail.Sent.Count);Equal("test@company.example",mail.Sent[0].To.Mailboxes.Single().Address);True(!mail.Sent[0].Attachments.Any());True(!done.Response.Contains("secret-test-value"));Equal(a.Id,(await Start(request)).Id);});
        foreach(var failure in new[]{"Connect","Authenticate","Send"})await check("SMTP diagnostic handles "+failure+" failure without automatic resend",async()=>{mail.Failure=failure;var a=await Start();var done=await Process(a.Id);Equal(failure=="Send"?"OutcomeUnknown":"Failed",done.State);var count=mail.Sent.Count;await Process(a.Id);Equal(count,mail.Sent.Count);True(done.Error.Length>0);mail.Failure="";});
        await check("interrupted SMTP diagnostics become outcome unknown on recovery",async()=>{var a=await Start();using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var test=(await db.EmailTests.FindAsync(a.Id))!;test.State="Sending";var job=await db.Jobs.SingleAsync(x=>x.ReferenceId==a.Id);job.State="Running";job.LeaseUtc=now.AddHours(-1);await db.SaveChangesAsync();await QueueWorker.Recover(db);Equal("OutcomeUnknown",test.State);Equal("Done",job.State);True(test.ActiveKey==null);});
        await check("SMTP recovery before submission can reconnect safely",async()=>{var a=await Start();using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var test=(await db.EmailTests.FindAsync(a.Id))!;test.State="Authenticating";var job=await db.Jobs.SingleAsync(x=>x.ReferenceId==a.Id);job.State="Running";job.LeaseUtc=now.AddHours(-1);await db.SaveChangesAsync();await QueueWorker.Recover(db);Equal("Ready",job.State);Equal("Accepted",(await Process(a.Id)).State);});
        await check("Live diagnostic still sends exclusively to the company test mailbox",async()=>{using var db=new Database(new DbContextOptionsBuilder<Database>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);var startup=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Safety:AllowLive","true"},{"Setup:Live.Enabled","true"},{"Setup:Environment","Live"},{"Setup:Smtp.Host","mail.company.example"},{"Setup:Smtp.From","sender@company.example"},{"Setup:Smtp.TestMailbox","test@company.example"}}).Build();var config=new Peppol.Infrastructure.Configuration(db,startup);var diagnostics=new EmailDiagnostics(db,config,new SmtpDelivery(config,mail));var test=await diagnostics.Start(Guid.NewGuid(),"test",DeliveryEnvironment.Live);Equal(DeliveryEnvironment.Live,test.Environment);await diagnostics.Run(await db.Jobs.SingleAsync());Equal("test@company.example",mail.Sent.Last().To.Mailboxes.Single().Address);db.PartnerPolicies.Add(new PartnerPolicy{Environment=DeliveryEnvironment.Live,Identifier=partner,PeppolOnly=true});await db.SaveChangesAsync();True(!await new Partners(db).PeppolOnly(new StoredDocument{Recipient=partner,Environment=DeliveryEnvironment.Test}));True(await new Partners(db).PeppolOnly(new StoredDocument{Recipient=partner,Environment=DeliveryEnvironment.Live}));});
        await check("diagnostics do not create invoice documents or document activity",async()=>{using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Equal(242,await db.Documents.CountAsync());True(!await db.Events.AnyAsync(e=>e.Action.StartsWith("Email diagnostic")&&e.DocumentId!=null));});
        await check("new partner queries translate for SQL Server and additive migration exists",()=>{using var db=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=not-connected;Database=Peppol;Integrated Security=true").Options);var sql=new Partners(db).Query(DeliveryEnvironment.Test).Where(x=>x.Name.Contains("test")&&x.Outgoing>0).OrderBy(x=>x.Name).Take(100).ToQueryString();True(sql.Contains("GROUP BY"));var script=db.GetService<IMigrator>().GenerateScript();True(script.Contains("CREATE TABLE PartnerPolicies"));True(script.Contains("CREATE TABLE EmailTests"));True(!script.Contains("DROP TABLE"));return Task.CompletedTask;});
    }
    private static readonly System.Text.Json.JsonSerializerOptions ApiClientOptions=Peppol.Desktop.ApiClient.Json;
    private static void True(bool value){if(!value)throw new Exception("Feature assertion failed.");}
    private static void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}, got {actual}");}
    private static async Task Reject(Func<Task> work){try{await work();}catch(InvalidOperationException){return;}throw new Exception("Expected policy rejection.");}
}
internal sealed class FakeSmtp:ISmtpSessionFactory
{
    public string Failure {get;set;}="";public List<MimeMessage> Sent {get;}=[];public Func<Task>? BeforeSend {get;set;}
    public ISmtpSession Create()=>new Session(this);
    private sealed class Session(FakeSmtp owner):ISmtpSession
    {
        public Task Connect(string host,int port){if(owner.Failure=="Connect")throw new IOException("TLS/network failure secret-test-value");return Task.CompletedTask;}
        public async Task Authenticate(string user,string password){if(owner.Failure=="Authenticate")throw new IOException("Credentials rejected secret-test-value");if(owner.BeforeSend!=null)await owner.BeforeSend();}
        public Task<string> Send(MimeMessage message){owner.Sent.Add(message);if(owner.Failure=="Send")throw new IOException("Connection lost after DATA secret-test-value");return Task.FromResult("250 Accepted secret-test-value");}
        public Task Disconnect()=>Task.CompletedTask;
        public void Dispose(){}
    }
}
