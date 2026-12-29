using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class InvoicePdfChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        var folder=Path.Combine(root,"invoice-pdfs");Directory.CreateDirectory(folder);
        await check("formatted invoice PDFs cover languages, VAT, discounts, credit notes and long multi-page content",async()=>
        {
            var xml=File.ReadAllBytes("samples/TEST-Invoice-Discount.xml");
            foreach(var language in new[]{"de","fr","en"})await File.WriteAllBytesAsync(Path.Combine(folder,$"invoice-discount-{language}.pdf"),InvoicePdf.Render(xml,DeliveryEnvironment.Test,language));
            var credit=Ubl.Parse(xml);credit.Root!.Name=XName.Get("CreditNote","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");credit.Root.SetAttributeValue("xmlns",credit.Root.Name.NamespaceName);
            foreach(var line in credit.Descendants(Ubl.Cac+"InvoiceLine").ToArray()){line.Name=Ubl.Cac+"CreditNoteLine";var quantity=line.Element(Ubl.Cbc+"InvoicedQuantity");if(quantity!=null)quantity.Name=Ubl.Cbc+"CreditedQuantity";}
            await File.WriteAllBytesAsync(Path.Combine(folder,"credit-note-de.pdf"),InvoicePdf.Render(Encoding.UTF8.GetBytes(credit.ToString()),DeliveryEnvironment.Test));
            var longXml=Ubl.Parse(xml);var template=new XElement(longXml.Root!.Element(Ubl.Cac+"InvoiceLine")!);longXml.Root.Elements(Ubl.Cac+"InvoiceLine").Remove();
            for(var i=1;i<=85;i++){var line=new XElement(template);line.Element(Ubl.Cbc+"ID")!.Value=i.ToString();line.Element(Ubl.Cac+"Item")!.Element(Ubl.Cbc+"Name")!.Value=$"Position {i}: long description for page-break checking and continuation across table pages. " + new string('W',80);longXml.Root.Add(line);}
            longXml.Root.Add(new XElement(Ubl.Cbc+"Note","FINAL-PDF-NOTE: Unicode Prüfung, Épreuve et échéance. "+new string('X',1000)));
            await File.WriteAllBytesAsync(Path.Combine(folder,"multipage-stress-de.pdf"),InvoicePdf.Render(Encoding.UTF8.GetBytes(longXml.ToString()),DeliveryEnvironment.Test));
            if(Directory.GetFiles(folder,"*.pdf").Any(x=>!File.ReadAllBytes(x).AsSpan().StartsWith("%PDF-"u8)))throw new InvalidOperationException("PDF header missing.");
        });
        using var factory=new TestFactory(Path.Combine(root,"pdf-regeneration-"+Guid.NewGuid()),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        await check("normal-user PDF upgrade preserves original evidence and uses the Test transmission with idempotent language-specific rendering",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var archive=scope.ServiceProvider.GetRequiredService<Archive>();var xml=File.ReadAllBytes("samples/TEST-Invoice-Discount.xml");var document=new StoredDocument{Number="RENDER-EXISTING",Direction="Outgoing",State=DocumentState.Delivered,Environment=DeliveryEnvironment.Test};db.Documents.Add(document);var original=await archive.Add(document,"original.xml","Original",xml);var sent=Ubl.TestCopy(xml,"ACTUAL TEST RECIPIENT","Test street","Test city","1234",TestFactory.Participant,"LU","LU00000101");var transmission=await archive.Add(document,"transmission.xml","Transmission",sent);var old=await archive.Add(document,"legacy.pdf","Rendering","%PDF-legacy-evidence"u8.ToArray());await db.SaveChangesAsync();
            async Task<ArtifactView> Generate(string language){var response=await client.PostAsJsonAsync($"/api/documents/{document.Id}/render-pdf",new PdfRenderingRequest(language));if(!response.IsSuccessStatusCode)throw new InvalidOperationException(await response.Content.ReadAsStringAsync());return (await response.Content.ReadFromJsonAsync<ArtifactView>())!;}
            var rendered=await Generate("de");var repeated=await Generate("de");var french=await Generate("fr");
            if(rendered.Id!=repeated.Id||french.Id==rendered.Id||rendered.Kind!="RenderingV2"||!rendered.Name.Contains(Archive.Hash(sent)))throw new InvalidOperationException("Rendering source or idempotence failed.");
            if(!(await archive.Read(old)).SequenceEqual("%PDF-legacy-evidence"u8.ToArray())||!(await archive.Read(original)).SequenceEqual(xml)||!(await archive.Read(transmission)).SequenceEqual(sent))throw new InvalidOperationException("Original evidence was changed.");
            if(await db.Attempts.AnyAsync(x=>x.DocumentId==document.Id)||(await db.Documents.AsNoTracking().SingleAsync(x=>x.Id==document.Id)).State!=DocumentState.Delivered)throw new InvalidOperationException("PDF export changed delivery.");
            if(!await db.Events.AnyAsync(x=>x.DocumentId==document.Id&&x.Action=="PDF rendering generated"&&x.Details.Contains(Archive.Hash(sent))))throw new InvalidOperationException("Rendering not audited.");
            using var rejected=await client.PostAsJsonAsync($"/api/documents/{document.Id}/render-pdf",new PdfRenderingRequest("xx"));if(rejected.StatusCode!=HttpStatusCode.BadRequest)throw new InvalidOperationException("Unsupported language accepted.");
            client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");using var anonymous=await client.PostAsJsonAsync($"/api/documents/{document.Id}/render-pdf",new PdfRenderingRequest());client.DefaultRequestHeaders.Remove("X-Test-Anonymous");if(anonymous.StatusCode!=HttpStatusCode.Unauthorized)throw new InvalidOperationException("Anonymous rendering accepted.");
            var incoming=new StoredDocument{Number="RENDER-INCOMING",Direction="Incoming",State=DocumentState.Received,Environment=DeliveryEnvironment.Test};db.Documents.Add(incoming);await archive.Add(incoming,"received.xml","Original",xml);await db.SaveChangesAsync();
            using var incomingResponse=await client.PostAsJsonAsync($"/api/documents/{incoming.Id}/render-pdf",new PdfRenderingRequest("en"));if(!incomingResponse.IsSuccessStatusCode)throw new InvalidOperationException("Incoming rendering failed.");var incomingPdf=(await incomingResponse.Content.ReadFromJsonAsync<ArtifactView>())!;if(!incomingPdf.Name.Contains(Archive.Hash(xml)))throw new InvalidOperationException("Incoming rendering source changed.");
            var live=new StoredDocument{Number="RENDER-LIVE",Environment=DeliveryEnvironment.Live};db.Documents.Add(live);await archive.Add(live,"private.xml","Original",xml);await db.SaveChangesAsync();using var denied=await client.PostAsJsonAsync($"/api/documents/{live.Id}/render-pdf",new PdfRenderingRequest());if(denied.IsSuccessStatusCode)throw new InvalidOperationException("Cross-environment PDF access allowed.");
        });
    }
}
