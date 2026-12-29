using System.Text;
using System.Xml;
using System.Xml.Linq;
namespace Peppol.Core;

public record EmbeddedAttachment(string FileName,string MimeCode,long Length);
public record PdfAttachment(Guid Id,string Name,byte[] Bytes);
public static class PeppolAttachments
{
    public const int MaximumTransmissionBytes=50_000_000;
    public const int MaximumPdfBytes=25_000_000;

    public static byte[] EmbedPdf(byte[] source,byte[] pdf,string filename,Guid artifactId) =>
        EmbedPdfs(source,[new(artifactId,filename,pdf)]);

    public static byte[] EmbedPdfs(byte[] source,IReadOnlyList<PdfAttachment> pdfs)
    {
        var xml=Ubl.Parse(source);
        var root=Ubl.Root(xml);
        if(xml.Descendants().Any(x=>x.Name.LocalName=="Signature"))throw new InvalidDataException("PeppolPdfSignedXml");
        var existing=root.Elements(Ubl.Cac+"AdditionalDocumentReference").ToArray();
        var names=existing.Descendants(Ubl.Cbc+"EmbeddedDocumentBinaryObject").Select(x=>(string?)x.Attribute("filename")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ids=existing.Select(x=>(string?)x.Element(Ubl.Cbc+"ID")).ToHashSet(StringComparer.Ordinal);
        var previous=existing.LastOrDefault();
        foreach(var pdf in pdfs)
        {
            var filename=Path.GetFileName(pdf.Name);
            if(pdf.Bytes.Length>MaximumPdfBytes||!pdf.Bytes.AsSpan().StartsWith("%PDF-"u8)||!filename.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("PdfFileLimit");
            var referenceId="ERP-PDF-"+pdf.Id.ToString("N");
            if(!names.Add(filename)||!ids.Add(referenceId))throw new InvalidDataException("PeppolPdfNameConflict");
            var reference=new XElement(Ubl.Cac+"AdditionalDocumentReference",
                new XElement(Ubl.Cbc+"ID",referenceId),
                new XElement(Ubl.Cbc+"DocumentDescription","ERP PDF attachment"),
                new XElement(Ubl.Cac+"Attachment",new XElement(Ubl.Cbc+"EmbeddedDocumentBinaryObject",
                    new XAttribute("mimeCode","application/pdf"),new XAttribute("filename",filename),Convert.ToBase64String(pdf.Bytes))));
            if(previous!=null)previous.AddAfterSelf(reference);
            else (root.Elements().FirstOrDefault(x=>x.Name==Ubl.Cac+"ProjectReference"||x.Name==Ubl.Cac+"AccountingSupplierParty")
                ??throw new InvalidDataException("Customer or supplier party is missing.")).AddBeforeSelf(reference);
            previous=reference;
        }
        using var output=new MemoryStream();using(var writer=XmlWriter.Create(output,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=false}))xml.Save(writer);
        if(output.Length>MaximumTransmissionBytes)throw new InvalidDataException("PeppolPdfTooLarge");return output.ToArray();
    }
    public static IReadOnlyList<EmbeddedAttachment> Read(byte[] source)=>Ubl.Root(Ubl.Parse(source)).Elements(Ubl.Cac+"AdditionalDocumentReference").Descendants(Ubl.Cbc+"EmbeddedDocumentBinaryObject").Select(x=>new EmbeddedAttachment((string?)x.Attribute("filename")??"",(string?)x.Attribute("mimeCode")??"",Convert.FromBase64String(x.Value).LongLength)).ToArray();

    public static byte[] WithoutLegacyPdf(byte[] transmission,Guid pdfId)
    {
        var xml=Ubl.Parse(transmission);
        var referenceId="ERP-PDF-"+pdfId.ToString("N");
        var reference=Ubl.Root(xml).Elements(Ubl.Cac+"AdditionalDocumentReference")
            .SingleOrDefault(element=>(string?)element.Element(Ubl.Cbc+"ID")==referenceId);
        if(reference==null)throw new InvalidDataException("PeppolPdfValidationRequired");
        reference.Remove();
        using var output=new MemoryStream();
        using(var writer=XmlWriter.Create(output,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=false}))xml.Save(writer);
        return output.ToArray();
    }
}
