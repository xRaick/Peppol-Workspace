using System.Net;
using System.Net.Http.Json;
using System.Text;
using MailKit.Net.Smtp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class InboxNotificationChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        var smtp=new Mail();using var factory=new TestFactory(Path.Combine(root,"inbox-notifications-"+Guid.NewGuid()),"","",smtp,allowLive:true);using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        void Assert(bool condition){if(!condition)throw new InvalidOperationException("Inbox notification check failed.");}
        async Task Setting(string key,string value){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var row=await db.Settings.FindAsync(key);if(row==null){row=new AppSetting{Key=key};db.Settings.Add(row);}row.Value=value;await db.SaveChangesAsync();}
        await Setting("Smtp.Host","mail.example");await Setting("Smtp.Port","587");await Setting("Smtp.From","peppol@example.com");await Setting("Smtp.TestMailbox","test@company.example");
        async Task<WorkItem> Seed(DeliveryEnvironment environment=DeliveryEnvironment.Test){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var document=new StoredDocument{Direction="Incoming",Environment=environment,Number="NOTICE-"+Guid.NewGuid().ToString("N"),Party="Supplier",OriginalHash=Guid.NewGuid().ToString("N"),State=DocumentState.Received};db.Documents.Add(document);InboxNotifications.Queue(db,document);await db.SaveChangesAsync();return await db.Jobs.SingleAsync(x=>x.ReferenceId==document.Id);}
        async Task Run(WorkItem job){using var scope=factory.Services.CreateScope();await scope.ServiceProvider.GetRequiredService<Processing>().Run(await scope.ServiceProvider.GetRequiredService<Database>().Jobs.SingleAsync(x=>x.Id==job.Id));}
        async Task<List<InboxNotification>> Rows(WorkItem job){using var scope=factory.Services.CreateScope();return await scope.ServiceProvider.GetRequiredService<Database>().InboxNotifications.AsNoTracking().Where(x=>x.DocumentId==job.ReferenceId).ToListAsync();}
        async Task Reject(Func<Task> action){try{await action();}catch(InvalidOperationException){return;}throw new InvalidOperationException("Expected notification refusal.");}
        await check("incoming invoice duplicate webhooks queue only one notification without blocking receipt",async()=>
        {
            client.DefaultRequestHeaders.Add("Authorization","Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("provider:a-long-test-webhook-password")));var content=Convert.ToBase64String(File.ReadAllBytes("samples/TEST-Invoice.xml"));
            for(var i=0;i<2;i++){var response=await client.PostAsJsonAsync("/webhooks/test",new{changeType="PEPPOL_DOCUMENT_RECEIVED",executionTimestamp=Guid.NewGuid(),peppolFileContent=content});Assert(response.IsSuccessStatusCode);using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var inbox=await db.Inbox.OrderByDescending(x=>x.ReceivedUtc).FirstAsync();await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x=>x.ReferenceId==inbox.Id));}
            using var verify=factory.Services.CreateScope();var database=verify.ServiceProvider.GetRequiredService<Database>();Assert(await database.Documents.CountAsync()==1&&await database.Jobs.CountAsync(x=>x.Kind==InboxNotifications.Kind)==1);client.DefaultRequestHeaders.Remove("Authorization");
        });
        await check("Test inbox notification stays in the company test mailbox even with a Live recipient set",async()=>
        {
            await Setting(InboxNotifications.RecipientSetting,"accounts@example.com");
            var job=await Seed();var before=smtp.Messages.Count;await Run(job);var rows=await Rows(job);Assert(smtp.Messages.Count==before+1&&rows.Single().State=="Accepted"&&smtp.Messages.Last().To.Mailboxes.Single().Address=="test@company.example"&&!smtp.Messages.Last().Attachments.Any()&&(smtp.Messages.Last().Subject??"").StartsWith("[TEST]"));await Run(job);Assert(smtp.Messages.Count==before+1);
            await Setting(InboxNotifications.RecipientSetting,TestFactory.InboxAddress);
        });
        await check("Live notification uses the deployment mailbox and preserves SMTP evidence",async()=>
        {
            using(var scope=factory.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<Database>();
                db.Settings.Remove((await db.Settings.FindAsync(InboxNotifications.RecipientSetting))!);
                await db.SaveChangesAsync();
            }
            var job=await Seed(DeliveryEnvironment.Live);var before=smtp.Messages.Count;await Run(job);
            var row=(await Rows(job)).Single();
            Assert(row.State=="Accepted"&&row.MessageId.Length>0&&row.Response.Contains("250")&&row.ArtifactId!=null);
            var message=smtp.Messages.Skip(before).Single();
            Assert(message.To.Mailboxes.Single().Address=="invoices@example.invalid"&&message.Cc.Count==0&&message.Bcc.Count==0&&!(message.Subject??"").StartsWith("[TEST]"));
        });
        await check("definite SMTP rejection retries the configured shared mailbox once",async()=>
        {
            var job=await Seed(DeliveryEnvironment.Live);smtp.RejectMailbox=TestFactory.InboxAddress;
            await Reject(()=>Run(job));Assert((await Rows(job)).Single().State=="Ready");
            var before=smtp.Messages.Count;smtp.RejectMailbox="";await Run(job);await Run(job);
            Assert(smtp.Messages.Count==before+1&&(await Rows(job)).Single().State=="Accepted");
        });
        await check("uncertain and interrupted SMTP notifications never automatically resubmit",async()=>
        {
            var job=await Seed();smtp.Unknown=true;await Reject(()=>Run(job));smtp.Unknown=false;var before=smtp.Messages.Count;await Reject(()=>Run(job));Assert(smtp.Messages.Count==before&&(await Rows(job)).Single().State=="OutcomeUnknown");
            var recovered=await Seed();using(var scope=factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<Database>();db.InboxNotifications.Add(new InboxNotification{DocumentId=recovered.ReferenceId,Environment=recovered.Environment,Mailbox="test@company.example",State="Sending",MessageId="interrupted"});await db.SaveChangesAsync();}await Reject(()=>Run(recovered));Assert(smtp.Messages.Count==before&&(await Rows(recovered)).Single().State=="OutcomeUnknown");
        });
        await check("legacy pending Live recipients are cancelled in favor of the shared address, with no duplicate after acceptance",async()=>
        {
            async Task SeedLegacy(WorkItem job,bool alreadyAccepted)
            {
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();
                db.InboxNotifications.AddRange(
                    new InboxNotification{DocumentId=job.ReferenceId,Environment=job.Environment,Mailbox="one@company.example",AudienceGroup="Peppol-Users",State=alreadyAccepted?"Accepted":"Ready"},
                    new InboxNotification{DocumentId=job.ReferenceId,Environment=job.Environment,Mailbox="two@company.example",AudienceGroup="Peppol-Users",State="Ready"});
                await db.SaveChangesAsync();
            }
            var pending=await Seed(DeliveryEnvironment.Live);await SeedLegacy(pending,false);
            var before=smtp.Messages.Count;await Run(pending);await Run(pending);
            Assert(smtp.Messages.Skip(before).Single().To.Mailboxes.Single().Address==TestFactory.InboxAddress);
            Assert((await Rows(pending)).Count(row=>row.State=="Cancelled")==2);
            var partial=await Seed(DeliveryEnvironment.Live);await SeedLegacy(partial,true);
            before=smtp.Messages.Count;await Run(partial);
            Assert(smtp.Messages.Count==before&&(await Rows(partial)).Count(row=>row.State=="Cancelled")==1);
        });
        await check("disabling notifications cancels queued mail",async()=>
        {
            var disabled=await Seed();smtp.ConnectionFails=true;await Reject(()=>Run(disabled));smtp.ConnectionFails=false;await Setting("Notifications.InboxEnabled","false");var before=smtp.Messages.Count;await Run(disabled);Assert(smtp.Messages.Count==before&&(await Rows(disabled)).All(x=>x.State=="Cancelled"));await Setting("Notifications.InboxEnabled","true");
        });
        await check("changed Test mailbox cannot leak queued notification to a previous or external recipient",async()=>
        {
            var job=await Seed();smtp.ConnectionFails=true;await Reject(()=>Run(job));smtp.ConnectionFails=false;await Setting("Smtp.TestMailbox","newtest@company.example");var before=smtp.Messages.Count;await Run(job);Assert(smtp.Messages.Count==before&&(await Rows(job)).Single().State=="Cancelled");await Setting("Smtp.TestMailbox","test@company.example");
        });
        await check("a Live mailbox change during SMTP connection reroutes unsent mail on retry",async()=>
        {
            var job=await Seed(DeliveryEnvironment.Live);
            var before=smtp.Messages.Count;
            smtp.OnConnect=()=>Setting(InboxNotifications.RecipientSetting,"replacement@example.com");
            try{await Reject(()=>Run(job));}
            finally{smtp.OnConnect=null;}
            Assert(smtp.Messages.Count==before);
            await Run(job);
            Assert(smtp.Messages.Skip(before).Single().To.Mailboxes.Single().Address=="replacement@example.com");
            Assert((await Rows(job)).Single(row=>row.Mailbox==TestFactory.InboxAddress).State=="Cancelled");
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            db.Settings.Remove((await db.Settings.FindAsync(InboxNotifications.RecipientSetting))!);
            await db.SaveChangesAsync();
        });
        await check("only admins can set a single valid inbox email address and Live uses the saved value",async()=>
        {
            var job=await Seed(DeliveryEnvironment.Live);
            Task<HttpResponseMessage> SaveRecipient(string address)=>client.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){[InboxNotifications.RecipientSetting]=address}));
            Assert((await SaveRecipient("accounts@example.com")).StatusCode==HttpStatusCode.Forbidden);
            Assert((await client.GetAsync("/api/admin/inbox-notifications?documentId="+job.ReferenceId)).StatusCode==HttpStatusCode.Forbidden);
            client.DefaultRequestHeaders.Add("X-Test-Admin","true");
            var defaults=await client.GetFromJsonAsync<Dictionary<string,string>>("/api/admin/settings");
            Assert(defaults![InboxNotifications.RecipientSetting]==TestFactory.InboxAddress);
            foreach(var invalid in new[]{"","person@example.com, external@example.com","one@example.com\r\nBcc: external@example.com"})
                Assert((await SaveRecipient(invalid)).StatusCode==HttpStatusCode.BadRequest);
            Assert((await SaveRecipient(" Accounts@example.com ")).IsSuccessStatusCode);
            var saved=await client.GetFromJsonAsync<Dictionary<string,string>>("/api/admin/settings");
            Assert(saved![InboxNotifications.RecipientSetting]=="accounts@example.com");
            Assert((await client.GetAsync("/api/admin/inbox-notifications?documentId="+job.ReferenceId)).IsSuccessStatusCode);
            client.DefaultRequestHeaders.Remove("X-Test-Admin");
            await Run(job);
            Assert(smtp.Messages.Last().To.Mailboxes.Single().Address=="accounts@example.com");
            await Setting(InboxNotifications.RecipientSetting,TestFactory.InboxAddress);
        });
        await check("notification migration adds durable per-document recipient uniqueness without destructive SQL",()=>
        {
            using var db=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=localhost;Database=NoConnection;Integrated Security=true;TrustServerCertificate=true").Options);
            var sql=db.GetService<IMigrator>().GenerateScript("20261022000200_PartnersAndEmailTests","20261109000300_InboxNotifications");Assert(sql.Contains("CREATE TABLE dbo.InboxNotifications")&&sql.Contains("CREATE UNIQUE INDEX IX_InboxNotifications_Environment_DocumentId_Mailbox")&&!sql.Contains("DROP TABLE"));return Task.CompletedTask;
        });
        await check("notification queue failures retain the received document and appear in document-scoped job diagnostics",async()=>
        {
            var job=await Seed();smtp.ConnectionFails=true;
            using(var scope=factory.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<Database>();var stored=await db.Jobs.SingleAsync(x=>x.Id==job.Id);
                try{await scope.ServiceProvider.GetRequiredService<Processing>().Run(stored);throw new InvalidOperationException("Expected SMTP failure");}
                catch(InvalidOperationException error){await ProcessingDiagnostics.Failure(db,stored,error,scope.ServiceProvider.GetRequiredService<OperationalLogs>());}
                Assert((await db.Documents.SingleAsync(x=>x.Id==job.ReferenceId)).State==DocumentState.Received);
                var jobs=await ProcessingDiagnostics.Jobs(db,DeliveryEnvironment.Test,"Active",null,job.ReferenceId,0);Assert(jobs.Items.Any(x=>x.Id==job.Id&&x.Failures==1));
            }
            smtp.ConnectionFails=false;
        });
        await check("per-recipient notification audit does not crowd out document activity",async()=>
        {
            using var scope=factory.Services.CreateScope();var dashboard=await DocumentQueries.Dashboard(scope.ServiceProvider.GetRequiredService<Database>(),DeliveryEnvironment.Test,DateTimeOffset.UtcNow);Assert(dashboard.Activity.All(x=>!x.Action.StartsWith("Inbox notification",StringComparison.Ordinal)));
        });
    }
    private sealed class Mail:ISmtpSessionFactory
    {
        public bool Unknown,ConnectionFails;public string RejectMailbox="";public List<MimeMessage> Messages=[];public Func<Task>? OnConnect;
        public ISmtpSession Create()=>new Session(this);
        private sealed class Session(Mail owner):ISmtpSession
        {
            public Task Connect(string host,int port){if(owner.ConnectionFails)throw new IOException("Test connection failure");return owner.OnConnect?.Invoke()??Task.CompletedTask;}
            public Task Authenticate(string username,string password)=>Task.CompletedTask;
            public Task<string> Send(MimeMessage message){owner.Messages.Add(message);if(owner.Unknown)throw new IOException("Interrupted DATA");if(message.To.Mailboxes.Single().Address==owner.RejectMailbox)throw new SmtpCommandException(SmtpErrorCode.RecipientNotAccepted,SmtpStatusCode.MailboxUnavailable,"550 rejected");return Task.FromResult("250 accepted by test SMTP server");}
            public Task Disconnect()=>Task.CompletedTask;public void Dispose(){}
        }
    }
}
