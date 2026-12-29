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

internal static class PeppolPdfChecks
{
    public static async Task Run(string root,string java,string jar,Func<string,Func<Task>,Task> check)
    {
        var original=File.ReadAllBytes("samples/TEST-Invoice.xml");var pdf=Encoding.ASCII.GetBytes("%PDF-1.4\nERP EXACT ORIGINAL\n%%EOF");
        void Assert(bool value){if(!value)throw new Exception("Peppol PDF check failed.");}
        void Reject(Action action,string key){try{action();}catch(InvalidDataException ex){Assert(ex.Message==key);return;}throw new Exception("Expected rejection: "+key);}
        byte[] Credit()
        {
            var xml=Ubl.Parse(original);var r=xml.Root!;r.Name=XName.Get("CreditNote","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");r.SetAttributeValue("xmlns",r.Name.NamespaceName);
            r.Element(Ubl.Cbc+"DueDate")?.Remove();var type=r.Element(Ubl.Cbc+"InvoiceTypeCode");if(type!=null){type.Name=Ubl.Cbc+"CreditNoteTypeCode";type.Value="381";}
            foreach(var line in r.Elements(Ubl.Cac+"InvoiceLine")){line.Name=Ubl.Cac+"CreditNoteLine";var quantity=line.Element(Ubl.Cbc+"InvoicedQuantity");if(quantity!=null)quantity.Name=Ubl.Cbc+"CreditedQuantity";}
            return Encoding.UTF8.GetBytes(xml.ToString());
        }
        await check("PDF embedding preserves original bytes and exact binary attachment for invoices and credit notes",()=>
        {
            foreach(var input in new[]{original,Credit()}){var hash=Archive.Hash(input);var copy=PeppolAttachments.EmbedPdf(input,pdf,"ERP-Ä.pdf",Guid.NewGuid());Assert(Archive.Hash(input)==hash);var rootXml=Ubl.Root(Ubl.Parse(copy));var binary=rootXml.Descendants(Ubl.Cbc+"EmbeddedDocumentBinaryObject").Single();Assert((string?)binary.Attribute("mimeCode")=="application/pdf"&&(string?)binary.Attribute("filename")=="ERP-Ä.pdf"&&Convert.FromBase64String(binary.Value).SequenceEqual(pdf));Assert(rootXml.Elements().ToList().IndexOf(rootXml.Element(Ubl.Cac+"AdditionalDocumentReference")!)<rootXml.Elements().ToList().IndexOf(rootXml.Element(Ubl.Cac+"AccountingSupplierParty")!));}
            return Task.CompletedTask;
        });
        await check("embedding preserves original attachments and rejects signed XML and duplicate filenames",()=>
        {
            var existing=PeppolAttachments.EmbedPdf(original,pdf,"existing.pdf",Guid.NewGuid());var next=PeppolAttachments.EmbedPdf(existing,pdf,"new.pdf",Guid.NewGuid());Assert(PeppolAttachments.Read(next).Select(a=>a.FileName).SequenceEqual(new[]{"existing.pdf","new.pdf"}));Reject(()=>PeppolAttachments.EmbedPdf(existing,pdf,"EXISTING.PDF",Guid.NewGuid()),"PeppolPdfNameConflict");var signed=Ubl.Parse(original);signed.Root!.AddFirst(new XElement(Ubl.Cac+"Signature"));Reject(()=>PeppolAttachments.EmbedPdf(Encoding.UTF8.GetBytes(signed.ToString()),pdf,"erp.pdf",Guid.NewGuid()),"PeppolPdfSignedXml");Reject(()=>PeppolAttachments.EmbedPdf(original,"not PDF"u8.ToArray(),"erp.pdf",Guid.NewGuid()),"PdfFileLimit");return Task.CompletedTask;
        });
        await check("combined XML and Base64 PDF enforce the final 50 MB transmission limit",()=>
        {
            var xml=Ubl.Parse(original);xml.Root!.Add(new XComment(new string('x',17_000_000)));var largePdf=new byte[25_000_000];"%PDF-"u8.CopyTo(largePdf);Reject(()=>PeppolAttachments.EmbedPdf(Encoding.UTF8.GetBytes(xml.ToString()),largePdf,"large.pdf",Guid.NewGuid()),"PeppolPdfTooLarge");return Task.CompletedTask;
        });
        if(!File.Exists(java)||!File.Exists(jar))return;
        using var factory=new TestFactory(Path.Combine(root,"peppol-pdf"),java,jar,allowLive:true);using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");var network=factory.Services.GetRequiredService<FakeNetwork>();
        async Task Setting(string key,string value){using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var row=await db.Settings.FindAsync(key);if(row==null)db.Settings.Add(new AppSetting{Key=key,Value=value});else row.Value=value;await db.SaveChangesAsync();}
        async Task<Guid> Seed(byte[] bytes,DeliveryEnvironment env=DeliveryEnvironment.Test)
        {using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{State=DocumentState.Ready,Environment=env,OriginalHash=Archive.Hash(bytes)};db.Documents.Add(d);Ubl.Read(bytes,d);await s.ServiceProvider.GetRequiredService<Archive>().Add(d,"original.xml","Original",bytes);await db.SaveChangesAsync();return d.Id;}
        async Task<HttpResponseMessage> Attach(Guid id,string name,byte[] bytes,bool peppol=true){using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes),"file",name);return await client.PostAsync($"/api/documents/{id}/pdf?peppol={peppol.ToString().ToLowerInvariant()}",form);}
        async Task Prepare(Guid id){using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var job=await db.Jobs.SingleAsync(j=>j.ReferenceId==id&&j.Kind=="Validate"&&j.State=="Ready");await s.ServiceProvider.GetRequiredService<Processing>().Run(job);}
        async Task<(StoredDocument Document,byte[] Transmission)> Get(Guid id){using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var a=s.ServiceProvider.GetRequiredService<Archive>();return((await db.Documents.FindAsync(id))!,await a.Read(await a.Of(id,"Transmission")));}
        var invoiceId=await Seed(original);
        await check("Peppol PDF upload queues validation and blocks send until the final Test transmission passes PHIVE",async()=>
        {
            Assert((await Attach(invoiceId,"ERP.pdf",pdf)).IsSuccessStatusCode);Assert(network.Requests.Count==0);Assert((await client.PostAsJsonAsync($"/api/documents/{invoiceId}/send",new SendApproval(true))).StatusCode==HttpStatusCode.BadRequest);await Prepare(invoiceId);var (d,bytes)=await Get(invoiceId);Assert(d.State==DocumentState.Ready&&PeppolAttachments.Read(bytes).Single().FileName=="ERP.pdf");var routed=new StoredDocument();Ubl.Read(bytes,routed);Assert(routed.Recipient==TestFactory.Participant);using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var archive=s.ServiceProvider.GetRequiredService<Archive>();Assert((await archive.Read(await archive.Of(invoiceId,"Original"))).SequenceEqual(original));var reports=JsonSerializer.Deserialize<RuleReport[]>(d.Validation)!;Assert(reports.Length==2&&reports.All(r=>r.Valid)&&reports[1].SourceSha256==Archive.Hash(bytes)&&reports[1].Source=="Transmission");Assert(await db.Artifacts.AnyAsync(a=>a.DocumentId==invoiceId&&a.Kind=="TransmissionPreparation"));await s.ServiceProvider.GetRequiredService<Documents>().EnsurePreparedPdf(d);
        });
        Guid oldTransmission=Guid.Empty;string oldHash="";
        await check("replacing PDF rebuilds from the original without duplicate managed attachments and preserves old evidence",async()=>
        {
            using(var previousScope=factory.Services.CreateScope()){var a=await previousScope.ServiceProvider.GetRequiredService<Archive>().Of(invoiceId,"Transmission");oldTransmission=a.Id;oldHash=a.Sha256;}
            Assert((await Attach(invoiceId,"ERP-final.pdf",pdf)).IsSuccessStatusCode);await Prepare(invoiceId);var(d,bytes)=await Get(invoiceId);Assert(d.State==DocumentState.Ready&&PeppolAttachments.Read(bytes).Single().FileName=="ERP-final.pdf");using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();Assert(await db.Artifacts.AnyAsync(a=>a.Id==oldTransmission&&a.Kind=="PreviousTransmission")&&await db.Artifacts.AnyAsync(a=>a.DocumentId==invoiceId&&a.Kind=="PreviousNavisionPdf"));
        });
        void Supported(StoredDocument d)=>network.Reply(200,JsonSerializer.Serialize(new[]{new{documentTypes=new[]{new{documentTypeIdentifier="busdox-docid-qns::"+d.DocumentType,processIdentifier="cenbii-procid-ubl::"+d.Process}}}}));
        await check("multi-file upload appends PDFs, rejects invalid batches atomically, and validates all attachments together",async()=>
        {
            async Task<HttpResponseMessage> Append(params (string Name,byte[] Bytes)[] files)
            {
                using var form=new MultipartFormDataContent();
                foreach(var file in files)form.Add(new ByteArrayContent(file.Bytes),"file",file.Name);
                return await client.PostAsync($"/api/documents/{invoiceId}/pdf?peppol=true&append=true",form);
            }
            Assert(!(await Append(("new.pdf",pdf),("invalid.pdf","invalid"u8.ToArray()))).IsSuccessStatusCode);
            Assert(!(await Append(("duplicate.pdf",pdf),("DUPLICATE.PDF",pdf))).IsSuccessStatusCode);
            Assert(!(await Append(("ERP-FINAL.pdf",pdf))).IsSuccessStatusCode);
            Assert((await Append(("Packing-slip.pdf",pdf),("Delivery-note.pdf",pdf))).IsSuccessStatusCode);
            Assert((await client.PostAsJsonAsync($"/api/documents/{invoiceId}/send",new SendApproval(true))).StatusCode==HttpStatusCode.BadRequest);
            await Prepare(invoiceId);
            var(document,bytes)=await Get(invoiceId);
            Assert(document.State==DocumentState.Ready);
            Assert(PeppolAttachments.Read(bytes).Select(file=>file.FileName).Order().SequenceEqual(new[]{"Delivery-note.pdf","ERP-final.pdf","Packing-slip.pdf"}));
            using var scope=factory.Services.CreateScope();
            var docs=scope.ServiceProvider.GetRequiredService<Documents>();
            var emailFiles=await docs.EmailFiles(document);
            Assert(emailFiles.Count==4&&emailFiles[0].Kind=="FallbackTransmission");
            var archive=scope.ServiceProvider.GetRequiredService<Archive>();
            Assert(PeppolAttachments.Read(await archive.Read(emailFiles[0])).Count==0);
        });
        await check("stale send review is rejected and only the validated PDF-bearing XML reaches the intercepted Test API",async()=>
        {
            var(d,bytes)=await Get(invoiceId);Supported(d);Assert((await client.PostAsJsonAsync($"/api/documents/{invoiceId}/send",new SendApproval(true,oldTransmission,oldHash))).StatusCode==HttpStatusCode.BadRequest);using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();Assert(!await db.Attempts.AnyAsync(a=>a.DocumentId==invoiceId));var transmission=await s.ServiceProvider.GetRequiredService<Archive>().Of(invoiceId,"Transmission");Supported(d);Assert((await client.PostAsJsonAsync($"/api/documents/{invoiceId}/send",new SendApproval(true,transmission.Id,transmission.Sha256))).IsSuccessStatusCode);Assert(!(await Attach(invoiceId,"late.pdf",pdf)).IsSuccessStatusCode);network.Reply(200,JsonSerializer.Serialize(new{operationId=Guid.NewGuid()}));var attempt=await db.Attempts.SingleAsync(a=>a.DocumentId==invoiceId);await s.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(j=>j.ReferenceId==attempt.Id));Assert(network.LastBody.Contains(Convert.ToBase64String(pdf))&&network.Requests.Last().Host=="api-test.digiteal.eu");
        });
        await check("credit note transmission with embedded ERP PDF passes real PHIVE validation",async()=>
        {var id=await Seed(Credit());Assert((await Attach(id,"credit.pdf",pdf)).IsSuccessStatusCode);await Prepare(id);var(d,bytes)=await Get(id);Assert(d.State==DocumentState.Ready&&d.Kind=="CreditNote"&&PeppolAttachments.Read(bytes).Single().FileName=="credit.pdf");});
        await check("business-rule-invalid invoice with PDF stays blocked and retains the exact candidate",async()=>
        {var xml=Ubl.Parse(original);xml.Root!.Element(Ubl.Cac+"LegalMonetaryTotal")!.Element(Ubl.Cbc+"PayableAmount")!.Value="9999.00";var id=await Seed(Encoding.UTF8.GetBytes(xml.ToString()));Assert((await Attach(id,"invalid.pdf",pdf)).IsSuccessStatusCode);await Prepare(id);using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();Assert((await db.Documents.FindAsync(id))!.State==DocumentState.Invalid&&!await db.Artifacts.AnyAsync(a=>a.DocumentId==id&&a.Kind=="Transmission")&&await db.Artifacts.AnyAsync(a=>a.DocumentId==id&&a.Kind=="TransmissionCandidate"));});
        await check("a PDF added through legacy email upload cannot silently bypass Peppol transmission revalidation",async()=>
        {var xml=Ubl.Parse(original);xml.Root!.Element(Ubl.Cbc+"ID")!.Value="LEGACY-PDF";var id=await Seed(Encoding.UTF8.GetBytes(xml.ToString()));Assert((await Attach(id,"email.pdf",pdf,false)).IsSuccessStatusCode);var response=await client.PostAsJsonAsync($"/api/documents/{id}/send",new SendApproval(true));Assert(response.StatusCode==HttpStatusCode.BadRequest&&(await response.Content.ReadAsStringAsync()).Contains("PeppolPdfValidationRequired"));});
        await check("legacy queued Peppol sends without current PDF validation stop before network and require renewed approval",async()=>
        {
            var xml=Ubl.Parse(original);xml.Root!.Element(Ubl.Cbc+"ID")!.Value="LEGACY-QUEUED-PDF";var input=Encoding.UTF8.GetBytes(xml.ToString());var id=await Seed(input);Assert((await Attach(id,"legacy.pdf",pdf,false)).IsSuccessStatusCode);using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var d=(await db.Documents.FindAsync(id))!;await s.ServiceProvider.GetRequiredService<Archive>().Add(d,"transmission.xml","Transmission",input);var attempt=new SendAttempt{DocumentId=id,Environment=d.Environment,ActiveKey=id.ToString("N")};var job=new WorkItem{Kind="Send",ReferenceId=attempt.Id,Environment=d.Environment};db.Attempts.Add(attempt);db.Jobs.Add(job);d.State=DocumentState.Queued;await db.SaveChangesAsync();var calls=network.Requests.Count;await s.ServiceProvider.GetRequiredService<Processing>().Run(job);Assert(network.Requests.Count==calls&&attempt.Status=="Cancelled"&&d.State==DocumentState.Imported&&await db.Jobs.AnyAsync(j=>j.ReferenceId==id&&j.Kind=="Validate"&&j.State=="Ready"));
        });
        await check("filename conflict during preparation blocks delivery and keeps the original embedded attachment",async()=>
        {
            var input=PeppolAttachments.EmbedPdf(original,pdf,"already.pdf",Guid.NewGuid());var id=await Seed(input);Assert((await Attach(id,"ALREADY.PDF",pdf)).IsSuccessStatusCode);await Prepare(id);using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var archive=s.ServiceProvider.GetRequiredService<Archive>();var d=(await db.Documents.FindAsync(id))!;Assert(d.State==DocumentState.Invalid&&d.Validation=="PeppolPdfNameConflict"&&(await archive.Read(await archive.Of(id,"Original"))).SequenceEqual(input)&&!await db.Artifacts.AnyAsync(a=>a.DocumentId==id&&a.Kind=="Transmission"));
        });
        await check("Live preparation preserves the real recipient and validates the PDF-bearing copy without any Live network call",async()=>
        {
            await Setting("Environment","Live");await Setting("Company.Identifier",TestFactory.Participant);var xml=Ubl.Parse(original);xml.Root!.Element(Ubl.Cbc+"ID")!.Value="LIVE-PREPARATION-ONLY";xml.Root.Element(Ubl.Cac+"AccountingCustomerParty")!.Element(Ubl.Cac+"Party")!.Element(Ubl.Cbc+"EndpointID")!.Value="LU99999999";var input=Encoding.UTF8.GetBytes(xml.ToString());var id=await Seed(input,DeliveryEnvironment.Live);var calls=network.Requests.Count;Assert((await Attach(id,"live-erp.pdf",pdf)).IsSuccessStatusCode);await Prepare(id);var(d,bytes)=await Get(id);var effective=new StoredDocument();Ubl.Read(bytes,effective);Assert(d.State==DocumentState.Ready&&effective.Recipient=="9938:LU99999999"&&network.Requests.Count==calls&&JsonSerializer.Deserialize<RuleReport[]>(d.Validation)!.Length==2);await Setting("Environment","Test");
        });
    }
}
