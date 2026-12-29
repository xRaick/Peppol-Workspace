using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class ReceivedAttachmentChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        void Assert(bool value){if(!value)throw new Exception("Received attachment check failed.");}
        var original=File.ReadAllBytes("samples/TEST-Invoice.xml");var pdf="%PDF-1.4\nORIGINAL RECEIVED ERP PDF\n%%EOF"u8.ToArray();var csv=Encoding.UTF8.GetBytes("Artikel;Betrag\nPrüfung;117,00\n");
        byte[] Xml(params (string Name,string Mime,string Base64)[] files)
        {
            var xml=Ubl.Parse(original);foreach(var file in files)xml.Root!.Element(Ubl.Cac+"AccountingSupplierParty")!.AddBeforeSelf(new XElement(Ubl.Cac+"AdditionalDocumentReference",new XElement(Ubl.Cbc+"ID","REF-"+file.Name),new XElement(Ubl.Cbc+"DocumentDescription","Received supporting document"),new XElement(Ubl.Cac+"Attachment",new XElement(Ubl.Cbc+"EmbeddedDocumentBinaryObject",new XAttribute("filename",file.Name),new XAttribute("mimeCode",file.Mime),file.Base64))));return Encoding.UTF8.GetBytes(xml.ToString());
        }
        using var factory=new TestFactory(Path.Combine(root,"received-attachments"),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        async Task<Guid> Seed(byte[] bytes,string direction="Incoming",DeliveryEnvironment env=DeliveryEnvironment.Test)
        {using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();var d=new StoredDocument{Number="RECEIVED-"+Guid.NewGuid(),Direction=direction,Environment=env,OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Received};db.Documents.Add(d);await s.ServiceProvider.GetRequiredService<Archive>().Add(d,"received-ubl.xml","Original",bytes);await db.SaveChangesAsync();return d.Id;}
        async Task<EmbeddedDocumentsView> List(Guid id)=>(await client.GetFromJsonAsync<EmbeddedDocumentsView>($"/api/documents/{id}/embedded"))!;
        string Route(Guid id,EmbeddedDocumentsView list,int index)=>$"/api/documents/{id}/embedded/{index}?sourceId={list.SourceId:D}&sourceSha256={list.SourceSha256}";
        var source=Xml(("ERP.pdf","application/pdf",Convert.ToBase64String(pdf)),("details.csv","text/csv","\n "+Convert.ToBase64String(csv)+"\r\n"));var id=await Seed(source);
        await check("ordinary users list and download exact received PDF and CSV bytes with source hashes and audit",async()=>
        {
            var list=await List(id);Assert(list.Items.Count==2&&list.SourceSha256==Archive.Hash(source)&&list.Items[0].Sha256==Archive.Hash(pdf));var expected=new[]{pdf,csv};for(var i=0;i<expected.Length;i++){using var result=await client.GetAsync(Route(id,list,i));Assert(result.StatusCode==HttpStatusCode.OK&&(await result.Content.ReadAsByteArrayAsync()).SequenceEqual(expected[i])&&result.Content.Headers.ContentType?.MediaType=="application/octet-stream"&&result.Content.Headers.ContentDisposition?.DispositionType=="attachment"&&result.Headers.GetValues("X-Content-Type-Options").Single()=="nosniff");}
            using var s=factory.Services.CreateScope();var db=s.ServiceProvider.GetRequiredService<Database>();Assert(await db.Events.CountAsync(e=>e.DocumentId==id&&e.Action=="Embedded file exported")==2);Assert((await s.ServiceProvider.GetRequiredService<Archive>().Read(await s.ServiceProvider.GetRequiredService<Archive>().Of(id,"Original"))).SequenceEqual(source)&&await db.Artifacts.CountAsync(a=>a.DocumentId==id)==1);
        });
        await check("attachment extraction works for invoice credit note and legacy SBD envelopes without changing source bytes",async()=>
        {
            var invoice=Ubl.Parse(source);var credit=Ubl.Parse(source);credit.Root!.Name=XName.Get("CreditNote","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");credit.Root.SetAttributeValue("xmlns",credit.Root.Name.NamespaceName);var envelope=new XDocument(new XElement(XName.Get("StandardBusinessDocument","http://www.unece.org/cefact/namespaces/StandardBusinessDocumentHeader"),new XElement(invoice.Root!)));
            foreach(var bytes in new[]{Encoding.UTF8.GetBytes(credit.ToString()),Encoding.UTF8.GetBytes(envelope.ToString())}){var doc=await Seed(bytes);var list=await List(doc);Assert(list.Items.Count==2&&(await client.GetByteArrayAsync(Route(doc,list,0))).SequenceEqual(pdf));}
        });
        await check("duplicates remain separate and supported PDF PNG JPEG CSV XLSX ODS types retain exact bytes",()=>
        {
            var mimes=new[]{"application/pdf","image/png","image/jpeg","text/csv","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","application/vnd.oasis.opendocument.spreadsheet"};var bytes=Xml(mimes.Select(m=>("same",m,Convert.ToBase64String(pdf))).ToArray());var parsed=EmbeddedDocumentReader.Read(bytes);Assert(parsed.Items.Count==6&&parsed.Items.All(a=>a.Downloadable)&&parsed.Items.Select(a=>a.Index).Distinct().Count()==6&&EmbeddedDocumentReader.Read(bytes,5).SelectedBytes!.SequenceEqual(pdf));return Task.CompletedTask;
        });
        await check("invalid Base64 empty files and unsupported types are visible but cannot be downloaded",async()=>
        {
            var doc=await Seed(Xml(("broken.pdf","application/pdf","%%%"),("empty.pdf","application/pdf",""),("program.exe","application/x-msdownload",Convert.ToBase64String(pdf)),("good.pdf","application/pdf",Convert.ToBase64String(pdf))));var list=await List(doc);Assert(list.Items.Select(a=>a.Error).SequenceEqual(new[]{"EmbeddedInvalidBase64","EmbeddedEmptyFile","EmbeddedTypeUnsupported",""}));for(var i=0;i<3;i++)Assert(!(await client.GetAsync(Route(doc,list,i))).IsSuccessStatusCode);Assert((await client.GetByteArrayAsync(Route(doc,list,3))).SequenceEqual(pdf));
        });
        await check("download filenames strip paths control characters reserved Windows names and unsafe MIME extensions",async()=>
        {
            var doc=await Seed(Xml(("../../invoice.pdf.exe","application/pdf",Convert.ToBase64String(pdf)),("C:\\private\\CON","application/pdf",Convert.ToBase64String(pdf))));var list=await List(doc);Assert(list.Items[0].Name=="invoice.pdf.exe.pdf"&&list.Items[1].Name=="_CON.pdf"&&list.Items.All(a=>a.Name.IndexOfAny(['/', '\\', ':'])<0));using var result=await client.GetAsync(Route(doc,list,0));Assert(result.Content.Headers.ContentDisposition?.FileNameStar=="invoice.pdf.exe.pdf"||result.Content.Headers.ContentDisposition?.FileName?.Trim('"')=="invoice.pdf.exe.pdf");Assert(EmbeddedDocumentReader.SafeName("\r\nA?.pdf",".pdf",0).IndexOfAny(['\r','\n','?'])<0);
        });
        await check("anonymous cross-environment cross-document and stale-source attachment access are rejected",async()=>
        {
            var list=await List(id);client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");Assert((await client.GetAsync($"/api/documents/{id}/embedded")).StatusCode==HttpStatusCode.Unauthorized&&(await client.GetAsync(Route(id,list,0))).StatusCode==HttpStatusCode.Unauthorized);client.DefaultRequestHeaders.Remove("X-Test-Anonymous");var live=await Seed(source,env:DeliveryEnvironment.Live);Assert(!(await client.GetAsync($"/api/documents/{live}/embedded")).IsSuccessStatusCode&&!(await client.GetAsync(Route(live,list,0))).IsSuccessStatusCode);var other=await Seed(source);Assert(!(await client.GetAsync(Route(other,list,0))).IsSuccessStatusCode&&!(await client.GetAsync(Route(id,list,-1))).IsSuccessStatusCode&&!(await client.GetAsync(Route(id,list,100))).IsSuccessStatusCode&&!(await client.GetAsync(Route(id,list with{SourceSha256="wrong"},0))).IsSuccessStatusCode);var outgoing=await Seed(source,"Outgoing");Assert(!(await client.GetAsync($"/api/documents/{outgoing}/embedded")).IsSuccessStatusCode);
        });
        await check("tampered source archive blocks extraction without an export audit",async()=>
        {
            var doc=await Seed(source);var list=await List(doc);using var s=factory.Services.CreateScope();var archive=s.ServiceProvider.GetRequiredService<Archive>();var file=await archive.Of(doc,"Original");File.AppendAllText(archive.Resolve(file.Key),"tampered");Assert(!(await client.GetAsync(Route(doc,list,0))).IsSuccessStatusCode&&!(await client.GetAsync($"/api/documents/{doc}/embedded")).IsSuccessStatusCode&&!await s.ServiceProvider.GetRequiredService<Database>().Events.AnyAsync(e=>e.DocumentId==doc&&e.Action=="Embedded file exported"));
        });
        await check("attachment count and source size are bounded and DTD references never resolve",()=>
        {
            var many=Xml(Enumerable.Range(0,101).Select(i=>($"file-{i}.pdf","application/pdf",Convert.ToBase64String(pdf))).ToArray());var list=EmbeddedDocumentReader.Read(many);Assert(list.Items.Count==100&&list.Warning=="EmbeddedCountLimit");var rejected=false;try{EmbeddedDocumentReader.Read(new byte[50_000_001]);}catch(InvalidDataException ex){rejected=ex.Message=="EmbeddedSourceTooLarge";}Assert(rejected);rejected=false;try{EmbeddedDocumentReader.Read(Encoding.UTF8.GetBytes("<!DOCTYPE Invoice [<!ENTITY leak SYSTEM 'file:///C:/secret'>]><Invoice>&leak;</Invoice>"));}catch(System.Xml.XmlException){rejected=true;}Assert(rejected);return Task.CompletedTask;
        });
        await check("old received documents need no backfill and external attachment links are never requested",async()=>
        {
            var xml=Ubl.Parse(original);xml.Root!.Element(Ubl.Cac+"AccountingSupplierParty")!.AddBeforeSelf(new XElement(Ubl.Cac+"AdditionalDocumentReference",new XElement(Ubl.Cbc+"ID","external"),new XElement(Ubl.Cac+"Attachment",new XElement(Ubl.Cac+"ExternalReference",new XElement(Ubl.Cbc+"URI","https://127.0.0.1/private")))));var doc=await Seed(Encoding.UTF8.GetBytes(xml.ToString()));Assert((await List(doc)).Items.Count==0&&factory.Services.GetRequiredService<FakeNetwork>().Requests.Count==0);
        });
    }
}
