using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Peppol.Core;
using Peppol.Contracts;
namespace Peppol.Infrastructure;

public sealed class Archive(Database db,Configuration config)
{
    static Archive(){PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows=true;}
    public static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    public async Task<string> PutRaw(DeliveryEnvironment env,Guid owner,byte[] bytes,string suffix)
    {
        var key=$"{env}/{owner:N}/{Guid.NewGuid():N}.{suffix}";var path=Resolve(key);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,FileOptions.WriteThrough|FileOptions.Asynchronous);await stream.WriteAsync(bytes);await stream.FlushAsync();stream.Flush(true);return key;
    }
    public string Resolve(string key)
    {
        var root=config.ArchiveRoot+Path.DirectorySeparatorChar;var path=Path.GetFullPath(Path.Combine(root,key));if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Invalid archive path.");return path;
    }
    public async Task<Artifact> Add(StoredDocument doc,string name,string kind,byte[] bytes)
    {
        var artifact=new Artifact{DocumentId=doc.Id,Name=Path.GetFileName(name),Kind=kind,Key=await PutRaw(doc.Environment,doc.Id,bytes,"bin"),Sha256=Hash(bytes),Length=bytes.Length};db.Artifacts.Add(artifact);return artifact;
    }
    public async Task<byte[]> Read(Artifact file){var bytes=await File.ReadAllBytesAsync(Resolve(file.Key));if(Hash(bytes)!=file.Sha256)throw new InvalidDataException("Archive integrity check failed.");return bytes;}
    public async Task<Artifact> Of(Guid id,string kind)=>await db.Artifacts.SingleAsync(x=>x.DocumentId==id&&x.Kind==kind);
    public async Task<Artifact> Rendering(StoredDocument document,byte[] source,string language="de")
    {
        if(language is not("de" or "fr" or "en"))throw new InvalidOperationException("Choose a supported PDF language.");
        var sourceHash=Hash(source);var name=$"ubl-rendering-v2-{language}-{sourceHash}.pdf";
        var existing=await db.Artifacts.Where(x=>x.DocumentId==document.Id&&x.Kind=="RenderingV2"&&x.Name==name).OrderBy(x=>x.Id).FirstOrDefaultAsync();
        if(existing!=null)return existing;
        var artifact=await Add(document,name,"RenderingV2",InvoicePdf.Render(source,document.Environment,language));
        db.Audit(document,"rendering","PDF rendering generated",JsonSerializer.Serialize(new{RendererVersion=InvoicePdf.Version,SourceSha256=sourceHash,Language=language,ArtifactId=artifact.Id}));return artifact;
    }
    public async Task<byte[]> Evidence(StoredDocument doc,string actor)
    {
        using var output=new MemoryStream();using(var zip=new ZipArchive(output,ZipArchiveMode.Create,true))
        {
            var manifest=new List<object>();
            foreach(var artifact in await db.Artifacts.Where(x=>x.DocumentId==doc.Id).ToListAsync())
            {
                var path=$"files/{artifact.Id:N}-{artifact.Name}";var data=await Read(artifact);await using(var stream=zip.CreateEntry(path).Open())await stream.WriteAsync(data);manifest.Add(new{path,artifact.Kind,artifact.Sha256,artifact.Length});
            }
            var events=await db.Events.Where(x=>x.DocumentId==doc.Id).OrderBy(x=>x.Id).ToListAsync();
            await Write(zip,"history.json",JsonSerializer.Serialize(events,new JsonSerializerOptions{WriteIndented=true}));
            await Write(zip,"timeline.txt",$"{doc.Environment} | {doc.Number} | {doc.Direction}\n"+string.Join("\n",events.Select(x=>$"{x.TimestampUtc:O} | {x.Actor} | {x.Action}\n{x.Details}\n")));
            await Write(zip,"manifest.json",JsonSerializer.Serialize(manifest,new JsonSerializerOptions{WriteIndented=true}));
        }
        db.Audit(doc,actor,"Evidence exported","Files verified against SHA-256 digests.");await db.SaveChangesAsync();return output.ToArray();
    }
    private static async Task Write(ZipArchive zip,string name,string value){await using var s=zip.CreateEntry(name).Open();await s.WriteAsync(Encoding.UTF8.GetBytes(value));}
}
