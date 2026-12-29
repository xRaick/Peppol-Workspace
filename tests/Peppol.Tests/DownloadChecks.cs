using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class DownloadChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"downloads-"+Guid.NewGuid()),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        await check("standard users download exact archived XML and PDFs for both directions and exports are audited",async()=>
        {
            foreach(var direction in new[]{"Outgoing","Incoming"})
            {
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var archive=scope.ServiceProvider.GetRequiredService<Archive>();var document=new StoredDocument{Number="DOWNLOAD-"+direction,Direction=direction,Environment=DeliveryEnvironment.Test};db.Documents.Add(document);
                var xml=Encoding.UTF8.GetBytes("<Invoice>exact archived bytes</Invoice>");var pdf=Encoding.ASCII.GetBytes("%PDF-1.4\n% synthetic download fixture\n");var original=await archive.Add(document,"original.xml","Original",xml);var rendering=await archive.Add(document,"rendering.pdf","Rendering",pdf);await db.SaveChangesAsync();
                foreach(var pair in new[]{(original,xml),(rendering,pdf)})
                {
                    using var result=await client.GetAsync($"/api/documents/{document.Id}/artifacts/{pair.Item1.Id}");if(result.StatusCode!=HttpStatusCode.OK||!(await result.Content.ReadAsByteArrayAsync()).SequenceEqual(pair.Item2)||result.Content.Headers.ContentDisposition==null)throw new InvalidOperationException("Archive download changed or missing attachment headers.");
                }
                if(db.Events.Count(x=>x.DocumentId==document.Id&&x.Action=="File exported")!=2)throw new InvalidOperationException("Download not audited.");
                client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");using var denied=await client.GetAsync($"/api/documents/{document.Id}/artifacts/{original.Id}");client.DefaultRequestHeaders.Remove("X-Test-Anonymous");if(denied.StatusCode!=HttpStatusCode.Unauthorized)throw new InvalidOperationException("Anonymous download allowed.");
                var live=new StoredDocument{Number="LIVE-PRIVATE",Environment=DeliveryEnvironment.Live};db.Documents.Add(live);var liveFile=await archive.Add(live,"private.xml","Original",xml);await db.SaveChangesAsync();using var cross=await client.GetAsync($"/api/documents/{live.Id}/artifacts/{liveFile.Id}");if(cross.IsSuccessStatusCode)throw new InvalidOperationException("Cross-environment download allowed.");
                using var wrongDocument=await client.GetAsync($"/api/documents/{document.Id}/artifacts/{liveFile.Id}");if(wrongDocument.IsSuccessStatusCode)throw new InvalidOperationException("Cross-document artifact download allowed.");
                File.AppendAllText(archive.Resolve(original.Key),"tampered");using var corrupt=await client.GetAsync($"/api/documents/{document.Id}/artifacts/{original.Id}");if(corrupt.IsSuccessStatusCode)throw new InvalidOperationException("Corrupt archived download allowed.");
            }
        });
    }
}
