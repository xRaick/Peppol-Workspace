using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class InboxProcessingChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"inbox-processing"),"","");
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        var json=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        json.Converters.Add(new JsonStringEnumConverter());

        static StoredDocument Document(string kind="Invoice",string direction="Incoming",DeliveryEnvironment environment=DeliveryEnvironment.Test)=>
            new(){Number=Guid.NewGuid().ToString("N"),OriginalHash=Guid.NewGuid().ToString("N"),Kind=kind,Direction=direction,Environment=environment,State=DocumentState.Received};
        var invoice=Document();
        var credit=Document("CreditNote");
        var outgoing=Document(direction:"Outgoing");
        var live=Document(environment:DeliveryEnvironment.Live);
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            db.Documents.AddRange(invoice,credit,outgoing,live);
            await db.SaveChangesAsync();
        }

        Task<HttpResponseMessage> Set(Guid id,bool? processed)=>
            client.PutAsJsonAsync($"/api/documents/{id}/inbox-processing",new InboxProcessingUpdate(processed));
        async Task<DocumentPage> Filter(string filter)=>
            (await client.GetFromJsonAsync<DocumentPage>("/api/documents/page?direction=Incoming&status="+filter,json))!;
        static void Assert(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(message);
        }

        await check("normal users can process and reopen received invoices with an idempotent audit and inbox filters",async()=>
        {
            Assert((await Filter("InboxUnprocessed")).Items.Single().Id==invoice.Id,"Existing received invoice missing from the unprocessed filter.");
            Assert((await Set(invoice.Id,true)).IsSuccessStatusCode&&(await Set(invoice.Id,true)).IsSuccessStatusCode,"Marking processed failed.");
            var item=(await Filter("InboxProcessed")).Items.Single();
            Assert(item.Id==invoice.Id&&item.InboxProcessed&&item.State==DocumentState.Received,"Processed status changed the receipt state or failed to filter.");
            Assert((await Filter("InboxUnprocessed")).TotalCount==0,"Processed invoice remains in the unprocessed filter.");
            Assert((await Set(invoice.Id,false)).IsSuccessStatusCode,"Reopening failed.");
            var detail=(await client.GetFromJsonAsync<DocumentDetail>($"/api/documents/{invoice.Id}",json))!;
            Assert(!detail.Document.InboxProcessed&&(await Filter("InboxUnprocessed")).Items.Single().Id==invoice.Id,"Reopened invoice is missing from the unprocessed filter.");
            Assert(detail.History.Select(entry=>entry.Action).SequenceEqual(new[]{"Inbox invoice marked processed","Inbox invoice reopened"}),"Missing or repeated processing history.");
            Assert(detail.History.All(entry=>entry.Actor.Length>0&&entry.TimestampUtc!=default),"Processing history must retain user and time.");
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            Assert(!await db.Jobs.AnyAsync()&&!await db.Attempts.AnyAsync(),"Changing the inbox status created an external delivery job.");
        });

        await check("inbox processing requires a received invoice in the active environment and an authenticated user",async()=>
        {
            foreach(var document in new[]{credit,outgoing,live})
                Assert((await Set(document.Id,true)).StatusCode==HttpStatusCode.BadRequest,"An ineligible document was marked processed.");
            Assert((await Set(invoice.Id,null)).StatusCode==HttpStatusCode.BadRequest,"A missing status was accepted.");
            client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");
            Assert((await Set(invoice.Id,true)).StatusCode==HttpStatusCode.Unauthorized,"Anonymous user changed invoice processing.");
            client.DefaultRequestHeaders.Remove("X-Test-Anonymous");
        });

        await check("SQL upgrade adds the invoice processing flag with an unprocessed default",()=>
        {
            using var db=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=not-connected;Database=Peppol;Integrated Security=true").Options);
            var sql=db.GetService<IMigrator>().GenerateScript("20261109000300_InboxNotifications","20261125000400_InboxInvoiceProcessing");
            Assert(sql.Contains("ADD [InboxProcessed] bit NOT NULL DEFAULT CAST(0 AS bit)")&&!sql.Contains("DROP"),"Migration must default existing invoices to unprocessed.");
            Assert(DocumentQueries.Filter(db,DeliveryEnvironment.Test,null,"Incoming","InboxProcessed",null,null,null).ToQueryString().Contains("[InboxProcessed]"),"Processing filter did not translate to SQL.");
            return Task.CompletedTask;
        });
    }
}
