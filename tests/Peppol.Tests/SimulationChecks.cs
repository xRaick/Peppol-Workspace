using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class SimulationChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        var smtp=new FakeSmtp();using var factory=new TestFactory(Path.Combine(root,"simulation"),"","",smtp);
        using var admin=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});admin.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");admin.DefaultRequestHeaders.Add("X-Test-Admin","true");
        using var user=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});user.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        var network=factory.Services.GetRequiredService<FakeNetwork>();
        void Assert(bool ok){if(!ok)throw new Exception("Simulation safety check failed.");}
        async Task Setting(string key,string value){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var item=await db.Settings.FindAsync(key);if(item==null)db.Settings.Add(new AppSetting{Key=key,Value=value});else item.Value=value;await db.SaveChangesAsync();}
        async Task Toggle(bool enabled){var response=await admin.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Test.SimulateRecipientMissing",enabled?"true":"false"}}));Assert(response.IsSuccessStatusCode);}
        async Task<Guid> Seed(bool restricted=false)
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var archive=scope.ServiceProvider.GetRequiredService<Archive>();
            var xml=Ubl.Parse(File.ReadAllBytes("samples/TEST-Invoice.xml"));var invoice=Ubl.Root(xml);invoice.Element(Ubl.Cbc+"ID")!.Value="TEST-SIM-"+Guid.NewGuid().ToString("N");var bytes=Encoding.UTF8.GetBytes(xml.ToString());
            var d=new StoredDocument{State=DocumentState.Ready,Environment=DeliveryEnvironment.Test,OriginalHash=Archive.Hash(bytes),RequiresPeppol=restricted};Ubl.Read(bytes,d);db.Documents.Add(d);await archive.Add(d,"original.xml","Original",bytes);await archive.Add(d,"transmission.xml","Transmission",bytes);await archive.Rendering(d,bytes);await db.SaveChangesAsync();return d.Id;
        }
        async Task<EmailDraft> Draft(Guid id)=>(await user.GetFromJsonAsync<EmailDraft>($"/api/documents/{id}/email"))!;
        async Task<Guid> Queue(Guid id){var draft=await Draft(id);var response=await user.PostAsJsonAsync($"/api/documents/{id}/email",new EmailApproval(draft.To,draft.Subject,draft.Body,true,ConfirmedWithoutPdf:true));Assert(response.IsSuccessStatusCode);using var scope=factory.Services.CreateScope();return (await scope.ServiceProvider.GetRequiredService<Database>().Jobs.SingleAsync(j=>j.Kind=="Email"&&scope.ServiceProvider.GetRequiredService<Database>().Attempts.Any(a=>a.Id==j.ReferenceId&&a.DocumentId==id))).Id;}
        async Task Run(Guid id){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();await scope.ServiceProvider.GetRequiredService<Processing>().Run((await db.Jobs.FindAsync(id))!);}
        foreach(var pair in new Dictionary<string,string>{{"Smtp.Host","mail.company.example"},{"Smtp.Port","587"},{"Smtp.From","sender@company.example"},{"Smtp.Username","user"},{"Smtp.Password","secret-test-value"}})await Setting(pair.Key,pair.Value);
        await check("recipient simulation defaults off, requires admin and rejects invalid values and Live selection",async()=>
        {
            using var scope=factory.Services.CreateScope();var config=scope.ServiceProvider.GetRequiredService<Configuration>();Assert(!await config.RecipientSimulation(DeliveryEnvironment.Test));
            Assert((await user.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Test.SimulateRecipientMissing","true"}}))).StatusCode==HttpStatusCode.Forbidden);
            Assert((await admin.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Test.SimulateRecipientMissing","yes"}}))).StatusCode==HttpStatusCode.BadRequest);
            Assert((await admin.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Test.SimulateRecipientMissing","true"},{"Environment","Live"}}))).StatusCode==HttpStatusCode.BadRequest);
            await Toggle(true);Assert(await scope.ServiceProvider.GetRequiredService<Database>().Events.AnyAsync(e=>e.Action=="Test recipient simulation enabled"&&e.Environment==DeliveryEnvironment.Test));Assert(!await config.RecipientSimulation(DeliveryEnvironment.Live));
        });
        var document=await Seed();
        await check("simulated absence archives explicit local evidence and never calls Digiteal",async()=>
        {
            var before=network.Requests.Count;Assert((await user.PostAsJsonAsync($"/api/documents/{document}/lookup",new{})).IsSuccessStatusCode);Assert(network.Requests.Count==before);
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Assert((await db.Documents.FindAsync(document))!.State==DocumentState.RecipientMissing);Assert(await db.Artifacts.AnyAsync(a=>a.DocumentId==document&&a.Kind=="SimulatedRecipientLookup"));Assert(await db.Events.AnyAsync(e=>e.DocumentId==document&&e.Action=="Recipient lookup simulated"&&e.Details.Contains("\"providerRequestMade\":false")));
            var detail=await user.GetStringAsync($"/api/documents/{document}");Assert(detail.Contains("\"lookupSimulated\":true")&&detail.Contains("\"recipientSimulation\":true"));Assert((await user.GetStringAsync("/api/documents/page")).Contains("\"lookupSimulated\":true"));Assert((await user.GetStringAsync("/api/session")).Contains("\"recipientSimulation\":true"));
        });
        await check("simulated lookup blocks send approval without creating a Peppol attempt",async()=>
        {
            var before=network.Requests.Count;Assert((await user.PostAsJsonAsync($"/api/documents/{document}/send",new SendApproval(true))).StatusCode==HttpStatusCode.BadRequest);Assert(network.Requests.Count==before);
            using var scope=factory.Services.CreateScope();Assert(!await scope.ServiceProvider.GetRequiredService<Database>().Attempts.AnyAsync(a=>a.DocumentId==document));
        });
        await check("simulated fallback requires approval and company mailbox and sends once with XML after explicit no-PDF approval",async()=>
        {
            var draft=await Draft(document);Assert(draft.LookupSimulated&&draft.To=="test@company.example"&&draft.Subject.Contains("[TEST SIMULATION]")&&draft.Attachments.Count==1);
            Assert((await user.PostAsJsonAsync($"/api/documents/{document}/email",new EmailApproval(draft.To,draft.Subject,draft.Body,false))).StatusCode==HttpStatusCode.BadRequest);
            Assert((await user.PostAsJsonAsync($"/api/documents/{document}/email",new EmailApproval("external@example.net",draft.Subject,draft.Body,true))).StatusCode==HttpStatusCode.BadRequest);
            var job=await Queue(document);var before=smtp.Sent.Count;await Run(job);await Run(job);Assert(smtp.Sent.Count==before+1);var message=smtp.Sent.Last();Assert(message.To.Mailboxes.Single().Address=="test@company.example"&&message.Subject?.StartsWith("[TEST SIMULATION]")==true&&message.Attachments.Count()==1);
            using var scope=factory.Services.CreateScope();Assert((await scope.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(document))!.State==DocumentState.EmailAccepted);
        });
        await check("turning simulation off blocks stale simulated fallback at preparation and worker execution",async()=>
        {
            var id=await Seed();Assert((await user.PostAsJsonAsync($"/api/documents/{id}/lookup",new{})).IsSuccessStatusCode);var stale=await Draft(id);var job=await Queue(id);await Toggle(false);var before=smtp.Sent.Count;Assert((await user.GetAsync($"/api/documents/{id}/email")).StatusCode==HttpStatusCode.BadRequest);Assert((await user.PostAsJsonAsync($"/api/documents/{id}/email",new EmailApproval(stale.To,stale.Subject,stale.Body,true))).StatusCode==HttpStatusCode.BadRequest);await Run(job);Assert(smtp.Sent.Count==before);
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Assert((await db.Documents.FindAsync(id))!.State==DocumentState.RecipientMissing);Assert((await db.Attempts.SingleAsync(a=>a.DocumentId==id)).Status=="Cancelled");
            var d=(await db.Documents.FindAsync(id))!;network.Reply(200,JsonSerializer.Serialize(new[]{new{documentTypes=new[]{new{documentTypeIdentifier="busdox-docid-qns::"+d.DocumentType,processIdentifier="cenbii-procid-ubl::"+d.Process}}}}));Assert((await user.PostAsJsonAsync($"/api/documents/{id}/lookup",new{})).IsSuccessStatusCode);using var verify=factory.Services.CreateScope();var docs=verify.ServiceProvider.GetRequiredService<Documents>();var refreshed=(await verify.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(id))!;Assert(refreshed.State==DocumentState.Ready&&!await docs.SimulatedLookup(refreshed));
        });
        await check("simulation is rechecked at the SMTP submission boundary",async()=>
        {
            await Toggle(true);var id=await Seed();Assert((await user.PostAsJsonAsync($"/api/documents/{id}/lookup",new{})).IsSuccessStatusCode);var job=await Queue(id);var before=smtp.Sent.Count;smtp.BeforeSend=()=>Toggle(false);try{await Run(job);}finally{smtp.BeforeSend=null;}Assert(smtp.Sent.Count==before);using var scope=factory.Services.CreateScope();Assert((await scope.ServiceProvider.GetRequiredService<Database>().Attempts.SingleAsync(a=>a.DocumentId==id)).Status=="Cancelled");
        });
        await check("simulated evidence cannot authorize fallback in Live",async()=>
        {
            await Toggle(true);using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{Environment=DeliveryEnvironment.Live,State=DocumentState.RecipientMissing};db.Documents.Add(d);db.Audit(d,"test","Recipient lookup simulated","Synthetic invalid Live evidence for guard verification.");await db.SaveChangesAsync();var blocked=false;try{await scope.ServiceProvider.GetRequiredService<Documents>().Draft(d);}catch(InvalidOperationException ex){blocked=ex.Message=="SimulationDisabledRecheck";}Assert(blocked);
        });
        await check("simulation cannot bypass legacy or partner Peppol-only policies",async()=>
        {
            await Toggle(true);var id=await Seed(true);Assert((await user.PostAsJsonAsync($"/api/documents/{id}/lookup",new{})).IsSuccessStatusCode);Assert((await user.GetAsync($"/api/documents/{id}/email")).StatusCode==HttpStatusCode.BadRequest);
            id=await Seed();Assert((await user.PostAsJsonAsync($"/api/documents/{id}/lookup",new{})).IsSuccessStatusCode);var job=await Queue(id);using(var scope=factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(id))!;db.PartnerPolicies.Add(new PartnerPolicy{Environment=d.Environment,Identifier=d.Recipient,PeppolOnly=true});await db.SaveChangesAsync();}var before=smtp.Sent.Count;await Run(job);Assert(smtp.Sent.Count==before);
        });
        await check("simulation blocks already queued Test Peppol work before external I/O",async()=>
        {
            var id=await Seed();Guid jobId;using(var scope=factory.Services.CreateScope()){var db=scope.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(id))!;d.State=DocumentState.Queued;var attempt=new SendAttempt{DocumentId=id,ActiveKey=id.ToString("N")};db.Attempts.Add(attempt);var job=new WorkItem{Kind="Send",ReferenceId=attempt.Id};db.Jobs.Add(job);await db.SaveChangesAsync();jobId=job.Id;}var before=network.Requests.Count;await Run(jobId);Assert(network.Requests.Count==before);using var verify=factory.Services.CreateScope();Assert((await verify.ServiceProvider.GetRequiredService<Database>().Attempts.SingleAsync(a=>a.DocumentId==id)).Status=="Cancelled");
        });
    }
}
