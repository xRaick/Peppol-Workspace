using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MimeKit;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class FallbackReviewChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        var smtp=new FakeSmtp();using var factory=new TestFactory(Path.Combine(root,"fallback-review"),"","",smtp);
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        void Assert(bool value){if(!value)throw new Exception("Fallback review check failed.");}
        async Task Setting(string key,string value){using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var item=await db.Settings.FindAsync(key);if(item==null)db.Settings.Add(new AppSetting{Key=key,Value=value});else item.Value=value;await db.SaveChangesAsync();}
        async Task<Guid> Seed(DeliveryEnvironment environment=DeliveryEnvironment.Test)
        {
            using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var archive=s.ServiceProvider.GetRequiredService<Archive>();
            var bytes=File.ReadAllBytes("samples/TEST-Email-Fallback.xml");var d=new StoredDocument{Environment=environment,State=DocumentState.RecipientMissing,OriginalHash=Guid.NewGuid().ToString()};Ubl.Read(bytes,d);db.Documents.Add(d);await archive.Add(d,"original.xml","Original",bytes);await archive.Add(d,"transmission.xml","Transmission",bytes);await archive.Rendering(d,bytes);await db.SaveChangesAsync();return d.Id;
        }
        async Task<EmailDraft> Draft(Guid id,string language="de")=>(await client.GetFromJsonAsync<EmailDraft>($"/api/documents/{id}/email?language={language}"))!;
        async Task<HttpResponseMessage> Attach(Guid id,string name,byte[] bytes){using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes),"file",name);return await client.PostAsync($"/api/documents/{id}/pdf",form);}
        EmailApproval Approval(EmailDraft draft)=>new(draft.To,draft.Subject,"Reviewed custom body",true,draft.Attachments.Select(a=>a.Id).ToArray(),draft.AttachmentFingerprint,ConfirmedWithoutPdf:true);
        foreach(var p in new Dictionary<string,string>{{"Smtp.Host","mail.company.example"},{"Smtp.Port","587"},{"Smtp.From","sender@company.example"}})await Setting(p.Key,p.Value);
        var id=await Seed();
        await check("fallback parses original buyer contact and summary while locking Test to the company mailbox",async()=>
        {
            var d=await Draft(id);Assert(d.To=="test@company.example"&&d.Document?.OriginalEmail=="billing@example.invalid"&&d.Document.Amount==117&&d.Document.Environment==DeliveryEnvironment.Test&&d.AttachmentFingerprint.Length==64&&d.Attachments.Count==1);
            using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var liveId=await Seed(DeliveryEnvironment.Live);var live=await s.ServiceProvider.GetRequiredService<Documents>().Draft((await db.Documents.FindAsync(liveId))!);Assert(live.To=="billing@example.invalid");
        });
        await check("fallback subject and message are localized in German French and English",async()=>
        {
            foreach(var pair in new[]{("de","Rechnung","Guten Tag"),("fr","Facture","Bonjour"),("en","Invoice","Hello")}){var d=await Draft(id,pair.Item1);Assert(d.Subject.Contains(pair.Item2)&&d.Body.Contains(pair.Item3));}
            var note=new StoredDocument{Kind="CreditNote",Number="CN",Amount=1234.56m,Currency="EUR"};Assert(FallbackEmailText.Create(note,"de","Company",false).Subject.Contains("Gutschrift")&&FallbackEmailText.Create(note,"fr","Company",false).Body.Contains("1"));
        });
        var pdf=Encoding.ASCII.GetBytes("%PDF-1.4\nERP ORIGINAL BYTES\n%%EOF");
        await check("ERP PDF upload rejects wrong extension signature oversized data and incoming documents",async()=>
        {
            Assert(!(await Attach(id,"bad.xml",pdf)).IsSuccessStatusCode);Assert(!(await Attach(id,"bad.pdf",Encoding.ASCII.GetBytes("not a PDF"))).IsSuccessStatusCode);Assert(!(await Attach(id,"large.pdf",new byte[25_000_001])).IsSuccessStatusCode);
            var incoming=await Seed();using(var s=factory.Services.CreateScope()){var db=s.ServiceProvider.GetRequiredService<Database>();(await db.Documents.FindAsync(incoming))!.Direction="Incoming";await db.SaveChangesAsync();}Assert(!(await Attach(incoming,"erp.pdf",pdf)).IsSuccessStatusCode);
        });
        var before=await Draft(id);
        await check("ERP PDF is archived unchanged and is the only PDF selected for email while XML remains mandatory",async()=>
        {
            Assert((await Attach(id,"ERP-Invoice.pdf",pdf)).IsSuccessStatusCode);var draft=await Draft(id);Assert(draft.Attachments.Count==2&&draft.Attachments.Count(a=>a.Kind=="Transmission")==1&&draft.Attachments.Single(a=>a.Kind=="NavisionPdf").Name=="ERP-Invoice.pdf"&&draft.AttachmentFingerprint!=before.AttachmentFingerprint);
            var artifact=draft.Attachments.Single(a=>a.Kind=="NavisionPdf");Assert((await client.GetByteArrayAsync($"/api/documents/{id}/artifacts/{artifact.Id}")).SequenceEqual(pdf));
        });
        await check("stale email approval cannot silently submit a newly attached PDF",async()=>Assert((await client.PostAsJsonAsync($"/api/documents/{id}/email",Approval(before))).StatusCode==HttpStatusCode.BadRequest));
        var reviewed=await Draft(id);
        await check("replacement PDF retains prior evidence and invalidates an earlier review",async()=>
        {
            Assert((await Attach(id,"ERP-Final.pdf",pdf)).IsSuccessStatusCode);Assert(!(await client.PostAsJsonAsync($"/api/documents/{id}/email",Approval(reviewed))).IsSuccessStatusCode);
            using var s=factory.Services.CreateScope();Assert(await s.ServiceProvider.GetRequiredService<Database>().Artifacts.AnyAsync(a=>a.DocumentId==id&&a.Kind=="PreviousNavisionPdf"));
        });
        await check("queued email sends exactly reviewed XML and ERP bytes with user-edited body and blocks later PDF changes",async()=>
        {
            var final=await Draft(id);Assert((await client.PostAsJsonAsync($"/api/documents/{id}/email",Approval(final))).IsSuccessStatusCode);Assert(!(await Attach(id,"too-late.pdf",pdf)).IsSuccessStatusCode);
            using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var attempt=await db.Attempts.SingleAsync(a=>a.DocumentId==id);var job=await db.Jobs.SingleAsync(j=>j.ReferenceId==attempt.Id);await s.ServiceProvider.GetRequiredService<Processing>().Run(job);
            Assert(smtp.Sent.Count==1);var message=smtp.Sent.Single();Assert(message.TextBody=="Reviewed custom body"&&message.To.Mailboxes.Single().Address=="test@company.example"&&message.Attachments.Count()==2);var part=message.Attachments.OfType<MimePart>().Single(a=>a.FileName=="ERP-Final.pdf");using var stream=new MemoryStream();part.Content!.DecodeTo(stream);Assert(stream.ToArray().SequenceEqual(pdf));
        });
        await check("email fallback reviews and sends every manually attached PDF",async()=>
        {
            var other=await Seed();
            using var form=new MultipartFormDataContent();
            form.Add(new ByteArrayContent(pdf),"file","invoice.pdf");
            form.Add(new ByteArrayContent(pdf),"file","delivery-note.pdf");
            Assert((await client.PostAsync($"/api/documents/{other}/pdf?append=true",form)).IsSuccessStatusCode);
            var draft=await Draft(other);
            Assert(draft.Attachments.Count==3);
            Assert(!(await client.PostAsJsonAsync($"/api/documents/{other}/email",new EmailApproval(draft.To,draft.Subject,draft.Body,true))).IsSuccessStatusCode);
            Assert((await client.PostAsJsonAsync($"/api/documents/{other}/email",Approval(draft) with{ConfirmedWithoutPdf=false})).IsSuccessStatusCode);
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            var attempt=await db.Attempts.SingleAsync(file=>file.DocumentId==other);
            await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(job=>job.ReferenceId==attempt.Id));
            Assert(smtp.Sent.Last().Attachments.OfType<MimePart>().Count(file=>file.FileName?.EndsWith(".pdf")==true)==2);
        });
        await check("PDF preparation remains available after a final rejected Peppol attempt but not an uncertain attempt",async()=>
        {
            var other=await Seed();using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();db.Attempts.Add(new SendAttempt{DocumentId=other,Environment=DeliveryEnvironment.Test,Status="Rejected",ActiveKey=null});await db.SaveChangesAsync();Assert((await Attach(other,"erp.pdf",pdf)).IsSuccessStatusCode);db.Attempts.Add(new SendAttempt{DocumentId=other,Environment=DeliveryEnvironment.Test,Status="OutcomeUnknown",ActiveKey=null});await db.SaveChangesAsync();Assert(!(await Attach(other,"erp.pdf",pdf)).IsSuccessStatusCode);
        });
        await check("generated renderings remain archived but email contains XML only without a user PDF",async()=>
        {
            var other=await Seed();var draft=await Draft(other);Assert(draft.Attachments.Count==1&&draft.Attachments.Single().Kind=="Transmission");
            using var s=factory.Services.CreateScope();Assert(await s.ServiceProvider.GetRequiredService<Database>().Artifacts.AnyAsync(a=>a.DocumentId==other&&a.Kind=="RenderingV2"));
        });
        await check("server rejects XML-only fallback without separate no-PDF confirmation",async()=>
        {
            var other=await Seed();var draft=await Draft(other);var approval=Approval(draft) with{ConfirmedWithoutPdf=false};var result=await client.PostAsJsonAsync($"/api/documents/{other}/email",approval);Assert(result.StatusCode==HttpStatusCode.BadRequest&&(await result.Content.ReadAsStringAsync()).Contains("EmailPdfConfirmationRequired"));
        });
        await check("explicit XML-only confirmation is audited and worker sends no generated PDF",async()=>
        {
            var other=await Seed();var draft=await Draft(other);Assert((await client.PostAsJsonAsync($"/api/documents/{other}/email",Approval(draft))).IsSuccessStatusCode);
            using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var attempt=await db.Attempts.SingleAsync(a=>a.DocumentId==other);Assert(System.Text.Json.JsonSerializer.Deserialize<EmailApproval>(attempt.Payload!)!.ConfirmedWithoutPdf);var beforeSent=smtp.Sent.Count;await s.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(j=>j.ReferenceId==attempt.Id));Assert(smtp.Sent.Count==beforeSent+1&&smtp.Sent.Last().Attachments.Count()==1&&smtp.Sent.Last().Attachments.OfType<MimePart>().Single().FileName!.EndsWith(".xml"));
        });
        await check("legacy queued generated-PDF and unconfirmed XML-only emails cancel before SMTP for renewed review",async()=>
        {
            foreach(var manifest in new[]{true,false})
            {
                var other=await Seed();using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(other))!;var files=await db.Artifacts.Where(a=>a.DocumentId==other&&(a.Kind=="Transmission"||a.Kind=="RenderingV2")).ToListAsync();
                var approval=new EmailApproval("test@company.example","Legacy","Legacy body",true,manifest?files.Select(a=>a.Id).ToArray():null,manifest?Documents.EmailFingerprint(d,files):"");var attempt=new SendAttempt{DocumentId=other,Environment=d.Environment,Channel="Email",Status="Queued",ActiveKey=other.ToString("N"),Payload=System.Text.Json.JsonSerializer.Serialize(approval)};d.State=DocumentState.EmailQueued;db.Attempts.Add(attempt);var job=new WorkItem{Kind="Email",ReferenceId=attempt.Id,Environment=d.Environment};db.Jobs.Add(job);await db.SaveChangesAsync();var beforeSent=smtp.Sent.Count;await s.ServiceProvider.GetRequiredService<Processing>().Run(job);Assert(smtp.Sent.Count==beforeSent&&attempt.Status=="Cancelled"&&d.State==DocumentState.RecipientMissing&&await db.Events.AnyAsync(e=>e.DocumentId==other&&e.Action=="Email review required"));
            }
        });
    }
}
