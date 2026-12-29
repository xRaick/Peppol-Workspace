using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class ReceivedAttachments(Database db,Archive archive)
{
    private async Task<Artifact> Source(StoredDocument document)
    {
        if(document.Direction!="Incoming")throw new InvalidOperationException("EmbeddedIncomingOnly");
        return await archive.Of(document.Id,"Original");
    }
    public async Task<EmbeddedDocumentsView> List(StoredDocument document)
    {
        var source=await Source(document);var parsed=EmbeddedDocumentReader.Read(await archive.Read(source));return new(source.Id,source.Sha256,parsed.Items,parsed.Warning);
    }
    public async Task<(EmbeddedDocumentView File,byte[] Bytes)> Download(StoredDocument document,int index,Guid sourceId,string sourceSha256,string actor)
    {
        if(index<0||index>=EmbeddedDocumentReader.MaximumCount)throw new InvalidDataException("EmbeddedFileUnavailable");
        var source=await Source(document);if(source.Id!=sourceId||source.Sha256!=sourceSha256)throw new InvalidOperationException("EmbeddedSourceChanged");
        var parsed=EmbeddedDocumentReader.Read(await archive.Read(source),index);var file=parsed.Items.SingleOrDefault(x=>x.Index==index)??throw new InvalidDataException("EmbeddedFileUnavailable");
        if(!file.Downloadable||parsed.SelectedBytes==null)throw new InvalidDataException(file.Error.Length>0?file.Error:"EmbeddedFileUnavailable");
        db.Audit(document,actor,"Embedded file exported",JsonSerializer.Serialize(new{SourceId=source.Id,SourceSha256=source.Sha256,file.Index,file.Name,file.MimeCode,file.Length,file.Sha256}));await db.SaveChangesAsync();return(file,parsed.SelectedBytes);
    }
}
