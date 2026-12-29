using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class DeletionChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"deletion"),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        var bytes="<invalid>deleted draft fixture</invalid>"u8.ToArray();Guid id=default;
        await check("unsent deletion requires confirmation and rejects anonymous requests",async()=>
        {
            using var scope=factory.Services.CreateScope();var docs=scope.ServiceProvider.GetRequiredService<Documents>();id=(await docs.Import(bytes,"delete.xml",false,"user")).Id;
            if((await client.PostAsJsonAsync($"/api/documents/{id}/delete",new DeleteApproval(false))).StatusCode!=HttpStatusCode.BadRequest)throw new Exception("Unconfirmed deletion accepted.");
            client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");var denied=await client.PostAsJsonAsync($"/api/documents/{id}/delete",new DeleteApproval(true));client.DefaultRequestHeaders.Remove("X-Test-Anonymous");if(denied.StatusCode!=HttpStatusCode.Unauthorized)throw new Exception("Anonymous deletion accepted.");
        });
        await check("normal users delete unsent drafts while preserving originals and append-only audit",async()=>
        {
            using var detail=System.Text.Json.JsonDocument.Parse(await client.GetStringAsync($"/api/documents/{id}"));if(!detail.RootElement.GetProperty("canDelete").GetBoolean())throw new Exception("Draft deletion missing.");
            var response=await client.PostAsJsonAsync($"/api/documents/{id}/delete",new DeleteApproval(true));if(response.StatusCode!=HttpStatusCode.OK)throw new Exception(await response.Content.ReadAsStringAsync());
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();
            if((await db.Documents.FindAsync(id))!.State!=DocumentState.Deleted||await db.Artifacts.CountAsync(a=>a.DocumentId==id)!=1||!await db.Events.AnyAsync(e=>e.DocumentId==id&&e.Action=="Unsent document deleted"))throw new Exception("Deletion lost evidence.");
            if(await db.Jobs.AnyAsync(j=>j.ReferenceId==id&&j.State!="Cancelled"))throw new Exception("Validation was not cancelled.");
            var original=await scope.ServiceProvider.GetRequiredService<Archive>().Read(await db.Artifacts.SingleAsync(a=>a.DocumentId==id));if(!original.SequenceEqual(bytes))throw new Exception("Original changed.");
        });
        await check("deleted drafts disappear from lists, dashboard, partners and cannot be sent or reopened",async()=>
        {
            foreach(var route in new[]{"documents","documents/page","dashboard","partners"}){var json=await client.GetStringAsync("/api/"+route);if(json.Contains(id.ToString()))throw new Exception("Deleted document leaked into "+route);}
            if((await client.GetAsync($"/api/documents/{id}")).IsSuccessStatusCode||(await client.PostAsJsonAsync($"/api/documents/{id}/send",new SendApproval(true))).IsSuccessStatusCode)throw new Exception("Deleted document remained actionable.");
        });
        await check("late validation cannot revive a deleted draft; deliberate reimport restores and revalidates it",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var docs=scope.ServiceProvider.GetRequiredService<Documents>();var d=(await db.Documents.FindAsync(id))!;
            await docs.Prepare(d);if(d.State!=DocumentState.Deleted)throw new Exception("Deleted draft revived.");
            var restored=await docs.Import(bytes,"delete.xml",false,"user");if(restored.Id!=id||restored.Duplicate||d.State!=DocumentState.Imported||!await db.Jobs.AnyAsync(j=>j.ReferenceId==id&&j.State=="Ready"))throw new Exception("Reimport did not restore draft.");
        });
        await check("incoming, queued, attempted, uncertain, completed and running-validation documents cannot be deleted",async()=>
        {
            foreach(var state in new[]{DocumentState.Queued,DocumentState.Submitting,DocumentState.Submitted,DocumentState.Delivered,DocumentState.OutcomeUnknown,DocumentState.EmailQueued,DocumentState.EmailAccepted,DocumentState.Received,DocumentState.Rejected})
            {
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{State=state};db.Documents.Add(d);await db.SaveChangesAsync();if(await scope.ServiceProvider.GetRequiredService<Documents>().CanDelete(d))throw new Exception("Unsafe state deletable: "+state);
            }
            foreach(var kind in new[]{"Incoming","Attempt","Running","Live"})
            {
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{State=DocumentState.Ready,Environment=kind=="Live"?DeliveryEnvironment.Live:DeliveryEnvironment.Test,Direction=kind=="Incoming"?"Incoming":"Outgoing"};db.Documents.Add(d);
                if(kind=="Attempt")db.Attempts.Add(new SendAttempt{DocumentId=d.Id,Status="Rejected"});if(kind=="Running")db.Jobs.Add(new WorkItem{ReferenceId=d.Id,Kind="Validate",State="Running"});await db.SaveChangesAsync();
                var result=await client.PostAsJsonAsync($"/api/documents/{d.Id}/delete",new DeleteApproval(true));if(result.StatusCode!=HttpStatusCode.BadRequest)throw new Exception("Unsafe deletion allowed: "+kind);
            }
        });
    }
}
