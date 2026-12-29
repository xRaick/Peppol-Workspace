using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Peppol.Core;
using Peppol.Contracts;
namespace Peppol.Infrastructure;

public record PreparedPdf(Guid Id,string Sha256);
public record TransmissionPreparation(Guid TransmissionId,string TransmissionSha256,string OriginalSha256,Guid? PdfId,string PdfSha256,IReadOnlyList<PreparedPdf>? Pdfs=null);

public sealed class Documents(Database db,Configuration config,Archive archive,Validation validator,Digiteal api,Partners partners,OperationalLogs logs)
{
    private const string CorrectedXmlKind = "CorrectedXml";

    public async Task<ImportResult> Import(byte[] bytes,string name,bool requiresPeppol,string actor)
    {
        if(bytes.Length==0||bytes.Length>25_000_000)throw new InvalidDataException("Choose an XML file between 1 byte and 25 MB.");
        var env=await config.Current();var hash=Archive.Hash(bytes);
        var existing=await db.Documents.SingleOrDefaultAsync(x=>x.Environment==env&&x.Direction=="Outgoing"&&x.OriginalHash==hash);
        if(existing!=null){if(existing.State==DocumentState.Deleted){existing.State=DocumentState.Imported;db.Jobs.Add(new WorkItem{Environment=env,Kind="Validate",ReferenceId=existing.Id});db.Audit(existing,actor,"Deleted draft reimported",Path.GetFileName(name));await db.SaveChangesAsync();return new(existing.Id,false,"Reimported. Validation is queued.");}db.Audit(existing,actor,"Duplicate import",Path.GetFileName(name));await db.SaveChangesAsync();return new(existing.Id,true,"This file is already archived.");}
        var d=new StoredDocument{Environment=env,RequiresPeppol=requiresPeppol,OriginalHash=hash,State=DocumentState.Imported};
        db.Documents.Add(d);await archive.Add(d,name,"Original",bytes);db.Audit(d,actor,"Imported",Path.GetFileName(name));
        db.Jobs.Add(new WorkItem{Environment=env,Kind="Validate",ReferenceId=d.Id});
        try{await db.SaveChangesAsync();}catch(DbUpdateException){db.ChangeTracker.Clear();var duplicate=await db.Documents.SingleOrDefaultAsync(x=>x.Environment==env&&x.Direction=="Outgoing"&&x.OriginalHash==hash);if(duplicate==null)throw;return new(duplicate.Id,true,"Another user already imported this file.");}
        return new(d.Id,false,"Archived. Validation is queued.");
    }
    public async Task Prepare(StoredDocument d)
    {
        if(d.State==DocumentState.Deleted)return;
        if(d.Direction!="Outgoing")throw new InvalidOperationException("Incoming originals cannot be submitted.");
        if(await db.Attempts.AnyAsync(x=>x.DocumentId==d.Id&&x.ActiveKey!=null))throw new InvalidOperationException("Document already has an active delivery attempt.");
        var original=await archive.Read(await archive.Of(d.Id,"Original"));
        try
        {
            Ubl.Read(original,d);
            var expected=d.Environment==DeliveryEnvironment.Test?config.TestIdentifier:await config.Get("Company.Identifier");
            if(d.Sender!=expected)throw new InvalidDataException("The supplier Peppol identifier does not match your company.");
            var originalReport=(await validator.Run(original)) with{Source="Original",SourceSha256=Archive.Hash(original)};
            var reports=new List<RuleReport>{originalReport};
            var correction=await ApprovedXmlCorrection(d.Id);
            var sending=correction==null?original:await archive.Read(correction);
            if(correction!=null)
                reports.Add((await validator.Run(sending)) with{Source="Corrected",SourceSha256=correction.Sha256});
            var pdfs=await ActivePdfs(d);
            if(d.Environment==DeliveryEnvironment.Test)
            {
                foreach(var key in new[]{"Company.Name","Company.Street","Company.City","Company.PostalCode"})if(string.IsNullOrWhiteSpace(await config.Get(key)))throw new InvalidOperationException("Complete the company test profile before validation: "+key);
                sending=Ubl.TestCopy(sending,await config.Get("Company.Name"),await config.Get("Company.Street"),await config.Get("Company.City"),await config.Get("Company.PostalCode"),
                    expected,await config.Get("Company.CountryCode"),config.TestVatNumber);
            }
            var baseXml=sending;
            if(pdfs.Count>0)
            {
                if(pdfs.Sum(pdf=>((pdf.Length+2)/3)*4)>PeppolAttachments.MaximumTransmissionBytes)
                    throw new InvalidDataException("PeppolPdfTooLarge");
                var attachments=new List<PdfAttachment>(pdfs.Count);
                foreach(var pdf in pdfs)attachments.Add(new(pdf.Id,pdf.Name,await archive.Read(pdf)));
                sending=PeppolAttachments.EmbedPdfs(baseXml,attachments);
            }
            var candidate=await archive.Add(d,"transmission.xml","TransmissionCandidate",sending);
            if(d.Environment==DeliveryEnvironment.Test||pdfs.Count>0)reports.Add((await validator.Run(sending)) with{Source="Transmission",SourceSha256=candidate.Sha256});
            await archive.Rendering(d,sending);
            d.Validation=JsonSerializer.Serialize(reports,new JsonSerializerOptions{WriteIndented=true});
            await archive.Add(d,$"validation-{DateTime.UtcNow:yyyyMMddHHmmss}.json","ValidationReport",Encoding.UTF8.GetBytes(d.Validation));
            d.State=reports.Skip(correction==null?0:1).All(x=>x.Valid)?DocumentState.Ready:DocumentState.Invalid;
            if(d.State==DocumentState.Ready)
            {
                var old=await db.Artifacts.SingleOrDefaultAsync(x=>x.DocumentId==d.Id&&x.Kind=="Transmission");if(old!=null)old.Kind="PreviousTransmission";
                candidate.Kind="Transmission";var transmission=candidate;
                var prepared=new TransmissionPreparation(transmission.Id,transmission.Sha256,d.OriginalHash,null,"",PdfManifest(pdfs));
                await archive.Add(d,PreparationName(transmission),"TransmissionPreparation",JsonSerializer.SerializeToUtf8Bytes(prepared));
                if(d.Environment==DeliveryEnvironment.Test&&pdfs.Count>0)
                    await archive.Add(d,FallbackXmlName(transmission),"FallbackTransmission",baseXml);
            }
            db.Audit(d,"validation","Validation completed",d.Validation);logs.Write(d.State==DocumentState.Invalid?"Warning":"Information","Validation",d.State==DocumentState.Invalid?"ValidationBlocked":"ValidationCompleted","See the archived validation report for business-rule results.",d.Environment,documentId:d.Id,number:d.Number);
        }
        catch(Exception ex) when(ex is System.Xml.XmlException or InvalidDataException or InvalidOperationException)
        {logs.Write("Warning","Validation","ValidationBlocked",ex.GetType().Name+": "+ex.Message,d.Environment,documentId:d.Id,number:d.Number);d.State=DocumentState.Invalid;d.Validation=ex.Message;db.Audit(d,"validation","Validation blocked",ex.Message);}
        await db.SaveChangesAsync();
    }
    public async Task<bool> CanDelete(StoredDocument d)=>d.Direction=="Outgoing"&&d.State is (DocumentState.Imported or DocumentState.Invalid or DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient or DocumentState.NeedsAttention)&&!await db.Attempts.AnyAsync(a=>a.DocumentId==d.Id)&&!await db.Jobs.AnyAsync(j=>j.ReferenceId==d.Id&&j.Kind=="Validate"&&j.State=="Running");

    public Task<bool> ValidationPending(StoredDocument d) =>
        db.Jobs.AnyAsync(job=>job.ReferenceId==d.Id&&job.Environment==d.Environment&&job.Kind=="Validate"&&(job.State=="Ready"||job.State=="Running"));

    public async Task<bool> CanRepairXml(StoredDocument d) =>
        d.State is (DocumentState.Invalid or DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient) &&
        await CanDelete(d) &&
        !await db.Jobs.AnyAsync(job=>job.ReferenceId==d.Id&&job.Kind=="Validate"&&job.State=="Ready") &&
        await ApprovedXmlCorrection(d.Id)==null;

    public async Task<XmlCorrectionReview> ReviewXmlCorrections(StoredDocument d)
    {
        if(d.Direction!="Outgoing")throw new InvalidOperationException("XmlRepairUnavailable");
        if(await ApprovedXmlCorrection(d.Id)!=null)return new("","",[],"XmlRepairAlreadyApplied");
        if(d.State==DocumentState.Imported)throw new InvalidOperationException("XmlRepairWaitValidation");
        if(!await CanRepairXml(d))throw new InvalidOperationException("XmlRepairUnavailable");
        return (await CreateXmlCorrectionReview(d)).Review;
    }

    public async Task ApproveXmlCorrections(StoredDocument d,XmlCorrectionApproval approval,string actor)
    {
        await config.EnsureEnvironment(d.Environment);
        if(!approval.Confirmed||!await CanRepairXml(d))throw new InvalidOperationException("XmlRepairUnavailable");
        var (review,xml)=await CreateXmlCorrectionReview(d);
        if(xml==null||review.SourceSha256!=approval.SourceSha256||review.CorrectedSha256!=approval.CorrectedSha256)
            throw new InvalidOperationException("XmlRepairChanged");

        await archive.Add(d,"corrected.xml",CorrectedXmlKind,xml);
        d.State=DocumentState.Imported;
        d.Validation="";
        db.Jobs.Add(new WorkItem{Kind="Validate",ReferenceId=d.Id,Environment=d.Environment});
        db.Audit(d,actor,"XML corrections approved",JsonSerializer.Serialize(new
        {
            review.SourceSha256,review.CorrectedSha256,
            Changes=review.Changes.GroupBy(change=>change.Rule).Select(group=>new{Rule=group.Key,Count=group.Count()})
        }));
        // The document rowversion also protects this state transition from a concurrent send or deletion.
        await db.SaveChangesAsync();
    }

    private Task<Artifact?> ApprovedXmlCorrection(Guid documentId) =>
        db.Artifacts.SingleOrDefaultAsync(file=>file.DocumentId==documentId&&file.Kind==CorrectedXmlKind);

    private async Task<(XmlCorrectionReview Review,byte[]? Xml)> CreateXmlCorrectionReview(StoredDocument d)
    {
        var original=await archive.Of(d.Id,"Original");
        var bytes=await archive.Read(original);
        UblCorrectionPlan proposal;
        try{proposal=UblCorrections.Propose(bytes,config.Registration);}
        catch(System.Xml.XmlException){return (new(original.Sha256,"",[],"XmlRepairUnsupported"),null);}
        return (new(original.Sha256,proposal.Xml==null?"":Archive.Hash(proposal.Xml),proposal.Changes,proposal.Notice),proposal.Xml);
    }
    public async Task SetInboxProcessed(StoredDocument document,bool processed,string actor)
    {
        if(document is not { Direction:"Incoming",Kind:"Invoice",State:DocumentState.Received })
            throw new InvalidOperationException("InboxProcessingRequiresReceivedInvoice");
        if(document.InboxProcessed==processed)return;

        document.InboxProcessed=processed;
        db.Audit(document,actor,processed?"Inbox invoice marked processed":"Inbox invoice reopened","");
        await db.SaveChangesAsync();
    }

    public async Task Delete(StoredDocument d,string actor,bool confirmed)
    {
        await config.EnsureEnvironment(d.Environment);
        if(!confirmed||!await CanDelete(d))throw new InvalidOperationException("DeleteDraftBlocked");
        var previous=d.State;d.State=DocumentState.Deleted;
        foreach(var job in await db.Jobs.Where(j=>j.ReferenceId==d.Id&&j.Environment==d.Environment&&j.Kind=="Validate"&&j.State!="Done").ToListAsync()){job.State="Cancelled";job.Error="";}
        db.Audit(d,actor,"Unsent document deleted",$"Previous status: {previous}. Original files and audit evidence retained.");
        // SQL rowversion prevents a concurrent send approval or validation from overwriting deletion.
        await db.SaveChangesAsync();
    }
    public async Task Lookup(StoredDocument d,string actor)
    {
        if(d.State is not (DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient))throw new InvalidOperationException("Validate the document before checking the recipient.");
        if (d.Environment==DeliveryEnvironment.Test && d.Sender!=config.TestIdentifier)
            throw new InvalidOperationException("The test participant has changed. Validate the document again.");
        if(await config.RecipientSimulation(d.Environment))
        {
            var evidence=JsonSerializer.Serialize(new{simulated=true,source="LOCAL_TEST_SIMULATION",outcome="Missing",originalRecipient=d.Recipient,effectiveTestRecipient=config.TestIdentifier,timestampUtc=DateTimeOffset.UtcNow,providerRequestMade=false});
            await archive.Add(d,$"simulated-recipient-lookup-{Guid.NewGuid():N}.json","SimulatedRecipientLookup",Encoding.UTF8.GetBytes(evidence));
            d.State=DocumentState.RecipientMissing;db.Audit(d,actor,"Recipient lookup simulated",evidence);await db.SaveChangesAsync();return;
        }
        try
        {
            var result=await api.Lookup(d);await archive.Add(d,$"recipient-lookup-{Guid.NewGuid():N}.json","RecipientLookup",Encoding.UTF8.GetBytes(result.Body));
            db.Audit(d,actor,"Recipient lookup",$"Original: {d.Recipient}; effective: {(d.Environment==DeliveryEnvironment.Test?config.TestIdentifier:d.Recipient)}; HTTP {result.Code}; {result.Outcome}\n{result.Body}");
            d.State=result.Outcome switch{"Supported"=>DocumentState.Ready,"Missing"=>DocumentState.RecipientMissing,"Unsupported"=>DocumentState.UnsupportedRecipient,_=>DocumentState.Ready};
            await db.SaveChangesAsync();
            if(result.Outcome=="Error")throw new InvalidOperationException(result.Code switch{401=>"DigitealLookupUnauthorized",403=>"DigitealLookupForbidden",404=>"DigitealLookupNotFound",_=>"The recipient lookup was inconclusive. Try again later; email fallback is unavailable."});
        }
        catch(HttpRequestException ex){db.Audit(d,actor,"Recipient lookup failed",ex.Message);await db.SaveChangesAsync();throw new InvalidOperationException("The directory could not be reached. Try again later.");}
    }
    public async Task QueueSend(StoredDocument d,string actor,bool confirmed,Guid? transmissionId=null,string transmissionHash="")
    {
        if(!confirmed)throw new InvalidOperationException("Confirm sending first.");await config.EnsureEnvironment(d.Environment);
        if(transmissionId==null&&await db.Artifacts.CountAsync(file=>file.DocumentId==d.Id&&file.Kind=="NavisionPdf")>1)
            throw new InvalidOperationException("PeppolTransmissionChanged");
        await EnsurePreparedPdf(d);await Lookup(d,actor);
        if(d.State!=DocumentState.Ready)throw new InvalidOperationException("The recipient cannot receive this document. Review the recipient result.");
        if(transmissionId!=null){var reviewed=await archive.Of(d.Id,"Transmission");if(reviewed.Id!=transmissionId||reviewed.Sha256!=transmissionHash)throw new InvalidOperationException("PeppolTransmissionChanged");}
        var attempt=new SendAttempt{DocumentId=d.Id,Environment=d.Environment,ActiveKey=d.Id.ToString("N")};db.Attempts.Add(attempt);db.Jobs.Add(new WorkItem{Environment=d.Environment,Kind="Send",ReferenceId=attempt.Id});d.State=DocumentState.Queued;db.Audit(d,actor,"Sending approved",$"Attempt {attempt.Id:D}");await db.SaveChangesAsync();
    }
    public async Task QueuePdfValidation(StoredDocument d,string actor)
    {
        d.State=DocumentState.Imported;d.Validation="";
        if(!await db.Jobs.AnyAsync(j=>j.ReferenceId==d.Id&&j.Kind=="Validate"&&j.State=="Ready"))db.Jobs.Add(new WorkItem{Kind="Validate",ReferenceId=d.Id,Environment=d.Environment});
        db.Audit(d,actor,"PDF transmission validation requested","Original XML retained. Transmission copy will be rebuilt and validated before Peppol sending.");
    }
    public Task<List<Artifact>> ActivePdfs(StoredDocument document)=>db.Artifacts
        .Where(file=>file.DocumentId==document.Id&&file.Kind=="NavisionPdf").OrderBy(file=>file.Name).ThenBy(file=>file.Id).ToListAsync();

    private static PreparedPdf[] PdfManifest(IEnumerable<Artifact> files)=>files.Select(file=>new PreparedPdf(file.Id,file.Sha256)).OrderBy(file=>file.Id).ToArray();
    private static string PreparationName(Artifact transmission)=>$"preparation-{transmission.Id:N}.json";
    private static string FallbackXmlName(Artifact transmission)=>$"fallback-{transmission.Id:N}.xml";

    // Older Test transmissions included the managed PDF in the XML used for email.
    // Preserve their routing when an attachment edit changes which PDFs should be sent.
    public async Task PreserveLegacyFallbackXml(StoredDocument document)
    {
        if(document.Environment!=DeliveryEnvironment.Test)return;
        var transmission=await db.Artifacts.SingleOrDefaultAsync(file=>file.DocumentId==document.Id&&file.Kind=="Transmission");
        if(transmission==null)return;
        var fallbackName=FallbackXmlName(transmission);
        if(await db.Artifacts.AnyAsync(file=>file.DocumentId==document.Id&&file.Kind=="FallbackTransmission"&&file.Name==fallbackName))return;
        var preparationName=PreparationName(transmission);
        var receipt=await db.Artifacts.SingleOrDefaultAsync(file=>file.DocumentId==document.Id&&file.Kind=="TransmissionPreparation"&&file.Name==preparationName);
        if(receipt==null)return;
        var preparation=JsonSerializer.Deserialize<TransmissionPreparation>(await archive.Read(receipt));
        if(preparation?.PdfId is Guid legacyId)
        {
            var baseXml=PeppolAttachments.WithoutLegacyPdf(await archive.Read(transmission),legacyId);
            await archive.Add(document,fallbackName,"FallbackTransmission",baseXml);
        }
    }

    public async Task EnsurePreparedPdf(StoredDocument d)
    {
        var pdfs=await ActivePdfs(d);if(pdfs.Count==0)return;
        var transmission=await db.Artifacts.SingleOrDefaultAsync(x=>x.DocumentId==d.Id&&x.Kind=="Transmission");
        if(transmission==null)throw new InvalidOperationException("PeppolPdfValidationRequired");
        var receipt=await db.Artifacts.SingleOrDefaultAsync(x=>x.DocumentId==d.Id&&x.Kind=="TransmissionPreparation"&&x.Name==PreparationName(transmission));
        if(receipt!=null)
        {
            var prepared=JsonSerializer.Deserialize<TransmissionPreparation>(await archive.Read(receipt));
            if(prepared!=null&&prepared.TransmissionId==transmission.Id&&prepared.TransmissionSha256==transmission.Sha256&&prepared.OriginalSha256==d.OriginalHash)
            {
                IReadOnlyList<PreparedPdf> manifest=prepared.Pdfs??(prepared.PdfId is Guid legacyId?[new(legacyId,prepared.PdfSha256)]:[]);
                if(manifest.SequenceEqual(PdfManifest(pdfs)))return;
            }
        }
        throw new InvalidOperationException("PeppolPdfValidationRequired");
    }
    public async Task<EmailDraft> Draft(StoredDocument d,string language="de")
    {
        await EnsureSimulationEmail(d);
        await partners.EnsureFallback(d);if(!Safety.CanFallback(d))throw new InvalidOperationException("Email fallback is available only for a confirmed missing recipient without a Peppol requirement.");
        var original=InvoiceReader.Read(await archive.Read(await archive.Of(d.Id,"Original")));
        var originalEmail=original.Customer.Email.Trim();if(!System.Net.Mail.MailAddress.TryCreate(originalEmail,out var parsedEmail)||parsedEmail.Address!=originalEmail||originalEmail.IndexOfAny(['\r','\n'])>=0)originalEmail="";
        var storedEmail=await partners.InvoiceEmail(d);
        var recipient=d.Environment==DeliveryEnvironment.Test?Safety.EmailRecipient(d.Environment,"",await config.Get("Smtp.TestMailbox")):storedEmail.Length>0?storedEmail:originalEmail;
        var files=await EmailFiles(d);
        var simulated=await SimulatedLookup(d);var text=FallbackEmailText.Create(d,language,await config.Get("Company.Name"),simulated);
        return new(recipient,text.Subject,text.Body,files.Select(x=>x.View() with{Name=EmailFileName(d,x)}).ToArray(),simulated,new(d.Number,d.Kind,d.Amount,d.Currency,original.Customer.Name,original.Customer.Identifier,originalEmail,d.Environment,storedEmail),EmailFingerprint(d,files),await CanAttachPdf(d));
    }
    public async Task<List<Artifact>> EmailFiles(StoredDocument d)
    {
        var source=await archive.Of(d.Id,d.Environment==DeliveryEnvironment.Test?"Transmission":"Original");
        if(d.Environment==DeliveryEnvironment.Test)
        {
            var fallbackName=FallbackXmlName(source);
            source=await db.Artifacts.SingleOrDefaultAsync(file=>file.DocumentId==d.Id&&file.Kind=="FallbackTransmission"&&file.Name==fallbackName)??source;
        }
        else source=await ApprovedXmlCorrection(d.Id)??source;
        return [source,..await ActivePdfs(d)];
    }
    public async Task QueueEmail(StoredDocument d,EmailApproval approval,string actor)
    {
        await EnsureSimulationEmail(d);
        await partners.EnsureFallback(d);if(!approval.Confirmed||!Safety.CanFallback(d))throw new InvalidOperationException("Review and approve the fallback email first.");
        if(d.Environment==DeliveryEnvironment.Live&&approval.ExpectedInvoiceEmail!=null&&!string.Equals(approval.ExpectedInvoiceEmail,await partners.InvoiceEmail(d),StringComparison.Ordinal))
            throw new InvalidOperationException("PartnerInvoiceEmailChanged");
        var recipient=Safety.EmailRecipient(d.Environment,approval.To,await config.Get("Smtp.TestMailbox"));
        if(d.Environment==DeliveryEnvironment.Test&&!string.Equals(recipient,approval.To,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Test emails must use the configured company mailbox.");
        if(string.IsNullOrWhiteSpace(approval.Subject)||approval.Subject.IndexOfAny(['\r','\n'])>=0)throw new InvalidOperationException("Enter a valid subject.");
        var files=await EmailFiles(d);var fingerprint=EmailFingerprint(d,files);
        if(approval.AttachmentIds==null&&files.Count>2)throw new InvalidOperationException("EmailAttachmentsChanged");
        if((approval.AttachmentIds!=null||!string.IsNullOrEmpty(approval.AttachmentFingerprint))&&
            (approval.AttachmentFingerprint!=fingerprint||approval.AttachmentIds==null||!approval.AttachmentIds.Order().SequenceEqual(files.Select(x=>x.Id).Order())))throw new InvalidOperationException("EmailAttachmentsChanged");
        CheckEmailPdfApproval(files,approval);
        var snapshot=approval with{To=recipient,AttachmentIds=files.Select(x=>x.Id).ToArray(),AttachmentFingerprint=fingerprint};
        var attempt=new SendAttempt{DocumentId=d.Id,Environment=d.Environment,Channel="Email",ActiveKey=d.Id.ToString("N"),Payload=JsonSerializer.Serialize(snapshot)};
        db.Attempts.Add(attempt);db.Jobs.Add(new WorkItem{Environment=d.Environment,Kind="Email",ReferenceId=attempt.Id});d.State=DocumentState.EmailQueued;db.Audit(d,actor,"Email approved",attempt.Payload);await db.SaveChangesAsync();
    }
    public static string EmailFingerprint(StoredDocument d,IEnumerable<Artifact> files)=>Archive.Hash(JsonSerializer.SerializeToUtf8Bytes(new{DocumentId=d.Id,d.Environment,Files=files.OrderBy(x=>x.Id).Select(x=>new{x.Id,x.Name,x.Sha256,x.Length})}));
    public async Task<bool> CanAttachPdf(StoredDocument d)=>!await db.Jobs.AnyAsync(j=>j.ReferenceId==d.Id&&j.Kind=="Validate"&&j.State=="Running")&&d.Direction=="Outgoing"&&d.State is (DocumentState.Imported or DocumentState.Invalid or DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient)&&!await db.Attempts.AnyAsync(a=>a.DocumentId==d.Id&&(a.ActiveKey!=null||a.Status=="Queued"||a.Status=="Submitting"||a.Status=="OutcomeUnknown"));
    public static string EmailFileName(StoredDocument d,Artifact file)
    {
        if(file.Kind is "NavisionPdf" or "PreviousNavisionPdf")return Path.GetFileName(file.Name);
        var name=new string(d.Number.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.');if(name.Length==0)name=d.Id.ToString("N");if(name.Length>100)name=name[..100];
        return name+(file.Kind is "Original" or "Transmission" or "FallbackTransmission" or CorrectedXmlKind?".xml":"-UBL.pdf");
    }
    public async Task<List<Artifact>> ApprovedEmailFiles(StoredDocument d,EmailApproval approval)
    {
        var files=approval.AttachmentIds==null?await EmailFiles(d):await db.Artifacts.Where(x=>x.DocumentId==d.Id&&approval.AttachmentIds.Contains(x.Id)).ToListAsync();
        if(approval.AttachmentIds!=null&&(files.Count!=approval.AttachmentIds.Count||EmailFingerprint(d,files)!=approval.AttachmentFingerprint))throw new InvalidOperationException("EmailAttachmentsChanged");
        CheckEmailPdfApproval(files,approval);
        return files.OrderBy(x=>x.Kind is "Original" or "Transmission" or "FallbackTransmission" or CorrectedXmlKind?0:1).ThenBy(file=>file.Name).ThenBy(file=>file.Id).ToList();
    }
    private static void CheckEmailPdfApproval(IEnumerable<Artifact> files,EmailApproval approval)
    {
        if(files.Any(x=>x.Kind is "Rendering" or "RenderingV2"))throw new InvalidOperationException("EmailReviewRequired");
        if(!files.Any(x=>x.Kind is "NavisionPdf" or "PreviousNavisionPdf")&&!approval.ConfirmedWithoutPdf)throw new InvalidOperationException("EmailPdfConfirmationRequired");
    }
    public async Task<bool> SimulatedLookup(StoredDocument d)=>await db.Events.Where(e=>e.DocumentId==d.Id&&e.Environment==d.Environment&&(e.Action=="Recipient lookup"||e.Action=="Recipient lookup simulated")).OrderByDescending(e=>e.Id).Select(e=>e.Action).FirstOrDefaultAsync()=="Recipient lookup simulated";
    public async Task EnsureSimulationEmail(StoredDocument d)
    {
        if(await SimulatedLookup(d)&&!await config.RecipientSimulation(d.Environment))throw new InvalidOperationException("SimulationDisabledRecheck");
    }
    public async Task Revalidate(StoredDocument d,string actor)
    {
        if(d.State is not(DocumentState.Invalid or DocumentState.Imported or DocumentState.Ready or DocumentState.UnsupportedRecipient or DocumentState.RecipientMissing))throw new InvalidOperationException("This document cannot be revalidated during delivery.");
        if(await db.Jobs.AnyAsync(x=>x.ReferenceId==d.Id&&x.Kind=="Validate"&&(x.State=="Ready"||x.State=="Running")))return;
        d.State=DocumentState.Imported;db.Jobs.Add(new WorkItem{Environment=d.Environment,Kind="Validate",ReferenceId=d.Id});db.Audit(d,actor,"Revalidation requested","");await db.SaveChangesAsync();
    }
}
