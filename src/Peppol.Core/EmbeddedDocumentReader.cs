using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Peppol.Contracts;
namespace Peppol.Core;

public record EmbeddedReadResult(IReadOnlyList<EmbeddedDocumentView> Items,byte[]? SelectedBytes,string Warning);
public static class EmbeddedDocumentReader
{
    public const int MaximumCount=100;
    public const int MaximumFileBytes=50_000_000;
    public const int MaximumTotalBytes=50_000_000;
    private static readonly IReadOnlyDictionary<string,string> Extensions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase)
    {
        ["application/pdf"]=".pdf",["image/png"]=".png",["image/jpeg"]=".jpg",["text/csv"]=".csv",
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"]=".xlsx",["application/vnd.oasis.opendocument.spreadsheet"]=".ods"
    };
    private static string Limit(string value,int length)=>value.Length<=length?value:value[..length];
    public static string SafeName(string value,string extension,int index)
    {
        var name=value.Replace('\\','/').Split('/').LastOrDefault()??"";name=Regex.Replace(name,"[<>:\"/\\\\|?*\\x00-\\x1F]","_").Trim().Trim('.');name=Limit(name,170).Trim().TrimEnd('.');
        if(name.Length==0)name="attachment-"+(index+1);
        if(Regex.IsMatch(name.Split('.')[0],"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase))name="_"+name;
        if(!name.EndsWith(extension,StringComparison.OrdinalIgnoreCase)&&!(extension==".jpg"&&name.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase)))name+=extension;
        return name;
    }
    public static EmbeddedReadResult Read(byte[] source,int? selectedIndex=null)
    {
        if(source.Length>MaximumTotalBytes)throw new InvalidDataException("EmbeddedSourceTooLarge");
        var root=Ubl.Root(Ubl.Parse(source));
        if(root.Name.NamespaceName!=$"urn:oasis:names:specification:ubl:schema:xsd:{root.Name.LocalName}-2")throw new InvalidDataException("EmbeddedXmlUnreadable");
        var entries=root.Elements(Ubl.Cac+"AdditionalDocumentReference").SelectMany(reference=>reference.Elements(Ubl.Cac+"Attachment").Elements(Ubl.Cbc+"EmbeddedDocumentBinaryObject").Select(binary=>(reference,binary))).Take(MaximumCount+1).ToArray();
        var result=new List<EmbeddedDocumentView>();byte[]? selected=null;long total=0;
        for(var index=0;index<Math.Min(entries.Length,MaximumCount);index++)
        {
            var(reference,binary)=entries[index];var originalName=Limit((string?)binary.Attribute("filename")??"",240);var mime=Limit(((string?)binary.Attribute("mimeCode")??"").Trim().ToLowerInvariant(),200);var error="";long length=0;var hash="";
            var supported=Extensions.TryGetValue(mime,out var extension);var name=SafeName(originalName,extension??".bin",index);
            if(!supported)error="EmbeddedTypeUnsupported";
            else if(binary.Value.Count(c=>!char.IsWhiteSpace(c))>((MaximumFileBytes+2L)/3)*4)error="EmbeddedFileTooLarge";
            else
            {
                try
                {
                    var bytes=Convert.FromBase64String(binary.Value);length=bytes.LongLength;
                    if(length>MaximumFileBytes||total+length>MaximumTotalBytes)error="EmbeddedFileTooLarge";
                    else if(length==0)error="EmbeddedEmptyFile";
                    else {total+=length;hash=Convert.ToHexString(SHA256.HashData(bytes));if(selectedIndex==index)selected=bytes;}
                }
                catch(FormatException){error="EmbeddedInvalidBase64";}
            }
            result.Add(new(index,name,originalName,mime,Limit(reference.Element(Ubl.Cbc+"DocumentDescription")?.Value??"",400),Limit(reference.Element(Ubl.Cbc+"ID")?.Value??"",200),length,hash,error));
        }
        return new(result,selected,entries.Length>MaximumCount?"EmbeddedCountLimit":"");
    }
}
