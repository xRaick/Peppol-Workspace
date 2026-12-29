using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;
using Peppol.Core;
using Peppol.Contracts;
namespace Peppol.Infrastructure;

public sealed class Processing(Database db,Configuration config,Archive archive,Documents documents,Digiteal api,Partners partners,SmtpDelivery smtpDelivery,EmailDiagnostics diagnostics,CompanyManagement companies,InboxNotifications notifications)
{
    public async Task Run(WorkItem job,CancellationToken cancellationToken=default)
    {
        if(job.Kind!="SmtpTest")await config.EnsureEnvironment(job.Environment);
        switch(job.Kind)
        {
            case "Validate": await documents.Prepare(await db.Documents.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment));break;
            case "Send": await Send(job);break;
            case "Email": await Email(job);break;
            case "SmtpTest": await diagnostics.Run(job);break;
            case "Webhook": await Webhook(job,cancellationToken);break;
            case InboxNotifications.Kind: await notifications.Run(job);break;
            case CompanyManagement.Register or CompanyManagement.Update: await companies.Run(job);break;
            default: throw new InvalidDataException("Unknown job type.");
        }
        job.State="Done";job.Error="";await db.SaveChangesAsync();
    }
    private async Task Send(WorkItem job)
    {
        var a=await db.Attempts.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment);var d=await db.Documents.SingleAsync(x=>x.Id==a.DocumentId);
        if(a.Status!="Queued")return;
        if(d.State!=DocumentState.Queued||a.ActiveKey==null){a.Status="Cancelled";a.ActiveKey=null;db.Audit(d,"worker","Queued send cancelled","Document state changed before transmission; review newer delivery evidence.");return;}
        if(await config.RecipientSimulation(d.Environment)||await documents.SimulatedLookup(d))
        {a.Status="Cancelled";a.ActiveKey=null;d.State=DocumentState.NeedsAttention;db.Audit(d,"worker","Peppol send blocked by simulation","No Peppol transmission was made. Recheck the recipient after disabling simulation.");await db.SaveChangesAsync();return;}
        try{await documents.EnsurePreparedPdf(d);}catch(InvalidOperationException ex)when(ex.Message=="PeppolPdfValidationRequired")
        {a.Status="Cancelled";a.ActiveKey=null;d.State=DocumentState.Imported;await documents.QueuePdfValidation(d,"worker");db.Audit(d,"worker","Peppol PDF review required","Queued transmission did not include the current ERP PDF validation. No provider submission; validate and approve again.");await db.SaveChangesAsync();return;}
        var bytes=await archive.Read(await archive.Of(d.Id,"Transmission"));var effective=new StoredDocument();Ubl.Read(bytes,effective);
        if(d.Environment==DeliveryEnvironment.Test&&(effective.Recipient!=config.TestIdentifier||effective.Sender!=config.TestIdentifier))throw new InvalidOperationException("Test recipient guard refused this document.");
        // Persist this boundary before external I/O. A crash beyond it never causes automatic resubmission.
        a.Status="Submitting";d.State=DocumentState.Submitting;db.Audit(d,"worker","Submission started",a.Id.ToString());await db.SaveChangesAsync();
        try
        {
            var response=await api.Send(a,bytes);await archive.Add(d,$"send-response-{a.Id:N}.json","SendResponse",Encoding.UTF8.GetBytes(response.Body));
            if(response.Code==200)
            {
                using var json=JsonDocument.Parse(response.Body);a.OperationId=Digiteal.Text(json.RootElement,"operationId");if(a.OperationId.Length==0)throw new InvalidDataException("Missing operation identifier.");
                a.Status="Submitted";d.State=DocumentState.Submitted;
            }
            else if(response.Code is 400 or 403 or 413)
            {a.Status="Rejected";a.ActiveKey=null;d.State=DocumentState.Rejected;}
            else{a.Status="OutcomeUnknown";d.State=DocumentState.OutcomeUnknown;}
            db.Audit(d,"worker",a.Status,$"HTTP {response.Code}\n{response.Body}");await db.SaveChangesAsync();
        }
        catch(Exception ex)
        {a.Status="OutcomeUnknown";d.State=DocumentState.OutcomeUnknown;db.Audit(d,"worker","Outcome unknown",ex.Message);await db.SaveChangesAsync();}
    }
    private async Task Email(WorkItem job)
    {
        var a=await db.Attempts.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment);var d=await db.Documents.SingleAsync(x=>x.Id==a.DocumentId);
        if(a.Status!="Queued")return;
        if(d.State!=DocumentState.EmailQueued||a.ActiveKey==null){a.Status="Cancelled";a.ActiveKey=null;db.Audit(d,"worker","Queued email cancelled","Document state changed before email submission.");return;}
        try{await partners.EnsureFallback(d,true);await documents.EnsureSimulationEmail(d);}catch(InvalidOperationException ex){a.Status="Cancelled";a.ActiveKey=null;d.State=ex.Message=="SimulationDisabledRecheck"?DocumentState.RecipientMissing:DocumentState.NeedsAttention;db.Audit(d,"worker","Email blocked by policy","Delivery restriction or disabled Test simulation prevents fallback.");await db.SaveChangesAsync();return;}
        var draft=JsonSerializer.Deserialize<EmailApproval>(a.Payload!)!;
        List<Artifact> files;
        try{files=await documents.ApprovedEmailFiles(d,draft);}
        catch(InvalidOperationException ex)when(ex.Message is "EmailReviewRequired" or "EmailPdfConfirmationRequired")
        {a.Status="Cancelled";a.ActiveKey=null;d.State=DocumentState.RecipientMissing;db.Audit(d,"worker","Email review required",ex.Message+"; No SMTP submission. Reopen email review and approve the current attachments.");await db.SaveChangesAsync();return;}
        var to=Safety.EmailRecipient(a.Environment,draft.To,await config.Get("Smtp.TestMailbox"));
        var message=new MimeMessage();message.From.Add(MailboxAddress.Parse(await config.Get("Smtp.From")));message.To.Add(MailboxAddress.Parse(to));message.Subject=draft.Subject;message.MessageId=MimeKit.Utils.MimeUtils.GenerateMessageId();message.Date=DateTimeOffset.UtcNow;
        if(await documents.SimulatedLookup(d)){message.Subject="[TEST SIMULATION] "+draft.Subject.Replace("[TEST SIMULATION] ","",StringComparison.Ordinal);db.Audit(d,"worker","Simulated fallback email prepared","Actual SMTP email to configured company test mailbox; provider absence was simulated.");}
        var body=new BodyBuilder{TextBody=draft.Body};foreach(var file in files)body.Attachments.Add(Documents.EmailFileName(d,file),await archive.Read(file));message.Body=body.ToMessageBody();
        using var eml=new MemoryStream();await message.WriteToAsync(eml);await archive.Add(d,$"email-{a.Id:N}.eml","EmailMessage",eml.ToArray());a.ProviderDocumentId=message.MessageId;
        var settings=await smtpDelivery.Settings();
        try
        {
            var response=await smtpDelivery.Send(settings,message,async stage=>{if(stage=="Sending"){await partners.EnsureFallback(d,true);await documents.EnsureSimulationEmail(d);a.Status="Submitting";db.Audit(d,"worker","Email submission started",message.MessageId);await db.SaveChangesAsync();}});a.Status="EmailAccepted";d.State=DocumentState.EmailAccepted;db.Audit(d,"worker","Accepted by mail server",$"Message-ID: {message.MessageId}\n{response}");await archive.Add(d,$"smtp-{a.Id:N}.txt","SmtpResponse",Encoding.UTF8.GetBytes(response));await db.SaveChangesAsync();
        }
        catch(Exception ex){if(a.Status=="Queued"&&ex is InvalidOperationException&&ex.Message=="SimulationDisabledRecheck"){a.Status="Cancelled";a.ActiveKey=null;d.State=DocumentState.RecipientMissing;db.Audit(d,"worker","Simulated fallback cancelled","Simulation disabled before SMTP submission. No email was sent.");}else{if(a.Status=="Queued"&&await partners.PeppolOnly(d)){a.Status="Cancelled";a.ActiveKey=null;d.State=DocumentState.NeedsAttention;}else{a.Status=a.Status=="Submitting"?"OutcomeUnknown":"Rejected";d.State=a.Status=="OutcomeUnknown"?DocumentState.OutcomeUnknown:DocumentState.Rejected;if(a.Status=="Rejected")a.ActiveKey=null;}db.Audit(d,"worker","Email outcome unknown",SmtpDelivery.Sanitize(ex.GetType().Name,settings));}await db.SaveChangesAsync();}

    }
    private async Task Webhook(WorkItem job,CancellationToken cancellationToken)
    {
        var inbox=await db.Inbox.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment);
        using var json=JsonDocument.Parse(inbox.Payload);var root=json.RootElement;var type=Digiteal.Text(root,"changeType");
        if(type.StartsWith("PEPPOL_",StringComparison.Ordinal))type=type[7..];
        var received=type is "DOCUMENT_RECEIVED" or "INVOICE_RECEIVED" or "CREDIT_NOTE_RECEIVED";
        var responseType=type is "MLR_RECEIVED" or "INVOICE_RESPONSE_RECEIVED";
        byte[]? bytes=null;
        if(received||responseType)
        {
            var content=Digiteal.Text(root,"peppolFileContent");
            bytes=content.Length>0?Convert.FromBase64String(content):await api.Download(inbox.Environment,root,cancellationToken);
            if(root.TryGetProperty("download",out var download)&&download.TryGetProperty("checksum",out var checksum))
            {
                var hash=Digiteal.Text(checksum,"sha256");
                if(hash.Length>0)
                {
                    byte[] expectedHash;
                    try { expectedHash=hash.Length==64&&hash.All(Uri.IsHexDigit)?Convert.FromHexString(hash):Convert.FromBase64String(hash); }
                    catch(FormatException) { throw new InvalidDataException("Incoming checksum is not a valid SHA-256 value."); }
                    if(expectedHash.Length!=32||!CryptographicOperations.FixedTimeEquals(expectedHash,SHA256.HashData(bytes)))
                        throw new InvalidDataException("Incoming checksum mismatch.");
                }
            }
            var response=PeppolResponse.Read(bytes,responseType?type:"");
            if(response!=null)
            {
                await ResponseNotification(inbox,root,response,bytes,type=="DOCUMENT_RECEIVED");
                return;
            }
            if(responseType)throw new InvalidDataException("Expected a UBL ApplicationResponse. Notification retained for retry and review.");
        }
        if(type is "DOCUMENT_RECEIVED" or "INVOICE_RECEIVED" or "CREDIT_NOTE_RECEIVED")
        {
            var identifier=Digiteal.Text(root,"recipientPeppolIdentifier");if(identifier.Length==0)identifier=Digiteal.Text(root,"receiverIdentifier");
            var expected=inbox.Environment==DeliveryEnvironment.Test?config.TestIdentifier:await config.Get("Company.Identifier");
            if(identifier.Length>0&&identifier!=expected)throw new InvalidDataException("Inbound recipient is not this company.");
            var hashValue=Archive.Hash(bytes!);var d=await db.Documents.SingleOrDefaultAsync(x=>x.Environment==inbox.Environment&&x.Direction=="Incoming"&&x.OriginalHash==hashValue);
            if(d==null)
            {
                d=new StoredDocument{Environment=inbox.Environment,Direction="Incoming",OriginalHash=hashValue,State=DocumentState.Received};Ubl.Read(bytes!,d);
                if(d.Recipient!=expected)throw new InvalidDataException("UBL recipient does not match company registration.");
                db.Documents.Add(d);await archive.Add(d,"received-envelope.xml","ReceivedEnvelope",bytes!);await archive.Add(d,"received-ubl.xml","Original",Ubl.Extract(bytes!));await archive.Rendering(d,bytes!);db.Audit(d,"Digiteal","Document received",$"Webhook {inbox.Id}");InboxNotifications.Queue(db,d);
            }
            inbox.DocumentId=d.Id;await AttachWebhook(d,inbox);return;
        }
        var operation=Digiteal.Text(root,"operationId");var reference=Digiteal.Text(root,"integratorDocumentId");var provider=Digiteal.Text(root,"peppolInstanceIdentifier");
        string[] references=[];
        var rawReceipt=Digiteal.Text(root,"peppolFileContent");
        if(rawReceipt.Length>0)
        {
            var receipt=Ubl.Parse(Convert.FromBase64String(rawReceipt));references=receipt.Descendants().Where(x=>x.Name.LocalName is "UAMessageIdentifier" or "InstanceIdentifier" or "ID").Select(x=>x.Value).Distinct().ToArray();
        }
        var attempt=await CallbackCorrelation.Resolve(db,inbox.Environment,operation,reference,provider,references);
        if(attempt==null)throw new InvalidDataException("Unmatched callback. Retained for reconciliation; the send response may still be pending.");
        var document=await db.Documents.SingleAsync(x=>x.Id==attempt.DocumentId&&x.Environment==inbox.Environment);inbox.DocumentId=document.Id;if(provider.Length>0)attempt.ProviderDocumentId=provider;if(operation.Length>0&&attempt.OperationId.Length==0)attempt.OperationId=operation;
        await AttachWebhook(document,inbox);var status=Digiteal.Text(root,"status");
        if(type=="SEND_PROCESSING_OUTCOME")
        {
            if(status=="OK")
            {if(document.State!=DocumentState.Delivered){document.State=DocumentState.Delivered;attempt.Status="Delivered";db.Audit(document,"Digiteal","Delivery confirmed",attempt.Id.ToString());}}
            else if(document.State!=DocumentState.Delivered)
            {
                document.State=status=="RECIPIENT_NOT_IN_PEPPOL"?DocumentState.RecipientMissing:DocumentState.Rejected;attempt.Status="Rejected";attempt.ActiveKey=null;
            }
        }
        else if(type=="TRANSPORT_ACK_RECEIVED")
        {
            // Store the signed transport receipt. Its contents remain visible; do not infer success from event name alone.
            db.Audit(document,"Digiteal","Transport receipt received","Review the archived signed receipt for delivery/non-delivery details.");
        }
        else if(type=="FUTURE_VALIDATION_FAILED")
        {
            db.Audit(document,"Digiteal",type,inbox.Payload);
        }
        else throw new InvalidDataException("Unsupported webhook type, retained for administrator review.");
        db.Audit(document,"Digiteal","Delivery notification",inbox.Payload);
    }
    private async Task ResponseNotification(InboxMessage inbox,JsonElement payload,PeppolResponse response,byte[] bytes,bool generic)
    {
        var expected=inbox.Environment==DeliveryEnvironment.Test?config.TestIdentifier:await config.Get("Company.Identifier");
        var recipient=Digiteal.Text(payload,"recipientPeppolIdentifier");if(recipient.Length==0)recipient=Digiteal.Text(payload,"receiverIdentifier");
        if((recipient.Length>0&&recipient!=expected)||(response.Recipient.Length>0&&response.Recipient!=expected))
            throw new InvalidDataException("Response recipient is not this company.");
        if(generic&&response.Recipient.Length==0)
            throw new InvalidDataException("Generic response receiver identifier is missing.");
        // Resolve every reference before changing a document. Ambiguous/unmatched evidence remains queued.
        var matches=new List<(StoredDocument Document,ResponseEntry Entry)>();
        foreach(var entry in response.Entries)
        {
            var attempt=await ResponseAttempt(inbox,payload,entry.Reference,generic,response);
            var document=await db.Documents.SingleAsync(x=>x.Id==attempt.DocumentId&&x.Environment==inbox.Environment&&x.Direction=="Outgoing");
            if(entry.Reference.Length>0&&entry.Reference!=document.Number&&entry.Reference!=attempt.Id.ToString()&&entry.Reference!=attempt.ProviderDocumentId)
                throw new InvalidDataException("Response document reference conflicts with its correlation identifiers.");
            if(response.Type=="INVOICE_RESPONSE_RECEIVED"&&response.Sender.Length>0&&response.Sender!=(inbox.Environment==DeliveryEnvironment.Test?config.TestIdentifier:document.Recipient))
                throw new InvalidDataException("Invoice response sender does not match the invoice customer.");
            matches.Add((document,entry));
        }
        foreach(var match in matches)
        {
            var document=match.Document;var entry=match.Entry;
            await AttachWebhook(document,inbox,bytes);
            var effective=response.IssuedUtc??inbox.ReceivedUtc;
            var applied=false;
            if(response.Type=="INVOICE_RESPONSE_RECEIVED")
            {
                var status=entry.Code switch{"AP"=>"BusinessAccepted","RE"=>"BusinessRejected","AB"=>"BusinessAcknowledged","IP"=>"BusinessInProcess","UQ"=>"BusinessQuery","CA"=>"BusinessConditional","PD"=>"BusinessPaid",_=>""};
                var previous=await db.Events.Where(x=>x.DocumentId==document.Id&&x.Action=="INVOICE_RESPONSE_RECEIVED").ToListAsync();
                var latest=previous.Select(BusinessResponseTime).Max();
                if(status.Length>0&&(latest==null||effective>latest))
                {
                    document.BusinessStatus=status;
                    applied=true;
                }
            }
            db.Audit(document,"Digiteal",response.Type,JsonSerializer.Serialize(new{entry.Code,entry.Reference,entry.Description,EffectiveUtc=effective,TimestampSource=response.IssuedUtc==null?"WebhookReceivedUtc":"ResponseIssueDateTime",Applied=applied,InboxId=inbox.Id}));
            inbox.DocumentId??=document.Id;
        }
    }

    private async Task<SendAttempt> ResponseAttempt(InboxMessage inbox,JsonElement payload,string reference,bool generic,PeppolResponse response)
    {
        var attempts=db.Attempts.Where(x=>x.Environment==inbox.Environment&&x.Channel=="Peppol");
        var operation=generic?"":Digiteal.Text(payload,"operationId");
        var integrator=generic?"":Digiteal.Text(payload,"integratorDocumentId");
        var provider=generic?"":Digiteal.Text(payload,"peppolInstanceIdentifier");
        var explicitMatch=await CallbackCorrelation.Resolve(db,inbox.Environment,operation,integrator,provider);
        if(explicitMatch!=null)return explicitMatch;
        if(reference.Length==0)throw new InvalidDataException("Response document reference is missing.");
        var referenced=await attempts.Where(x=>x.Id.ToString()==reference||(x.ProviderDocumentId!=""&&x.ProviderDocumentId==reference)).Take(2).ToListAsync();
        if(referenced.Count==0)
        {
            var documents=db.Documents.Where(x=>x.Environment==inbox.Environment&&x.Direction=="Outgoing"&&x.Number==reference);
            if(response.Type=="INVOICE_RESPONSE_RECEIVED"&&response.Sender.Length>0&&inbox.Environment!=DeliveryEnvironment.Test)
                documents=documents.Where(x=>x.Recipient==response.Sender);
            referenced=await attempts.Where(x=>documents.Select(d=>d.Id).Contains(x.DocumentId)).Take(2).ToListAsync();
        }
        if(referenced.Count!=1)throw new InvalidDataException("Response cannot be uniquely matched to a Peppol send attempt. Notification retained for reconciliation.");
        CallbackCorrelation.Validate(referenced[0],operation,integrator,provider);
        return referenced[0];
    }

    private static DateTimeOffset? BusinessResponseTime(AuditEvent audit)
    {
        using var json=JsonDocument.Parse(audit.Details);
        var root=json.RootElement;
        if(root.TryGetProperty("EffectiveUtc",out var time))return root.TryGetProperty("Applied",out var applied)&&applied.GetBoolean()?time.GetDateTimeOffset():null;
        // Preserve ordering against evidence written by older worker versions, too.
        var file=Digiteal.Text(root,"peppolFileContent");
        return file.Length>0?PeppolResponse.Read(Convert.FromBase64String(file),"INVOICE_RESPONSE_RECEIVED")?.IssuedUtc??audit.TimestampUtc:audit.TimestampUtc;
    }

    private async Task AttachWebhook(StoredDocument d,InboxMessage inbox,byte[]? receivedFile=null)
    {
        async Task Add(string name,string kind,byte[] data)
        {
            if(!db.Artifacts.Local.Any(x=>x.DocumentId==d.Id&&x.Name==name)&&!await db.Artifacts.AnyAsync(x=>x.DocumentId==d.Id&&x.Name==name))
                await archive.Add(d,name,kind,data);
        }
        await Add($"webhook-{inbox.Id:N}.raw","ProviderWebhook",await File.ReadAllBytesAsync(archive.Resolve(inbox.RawKey)));
        await Add($"webhook-{inbox.Id:N}.json","ProviderNotification",Encoding.UTF8.GetBytes(inbox.Payload));
        using var json=JsonDocument.Parse(inbox.Payload);var file=Digiteal.Text(json.RootElement,"peppolFileContent");
        var content=receivedFile??(file.Length>0?Convert.FromBase64String(file):null);
        if(content!=null)await Add($"provider-document-{inbox.Id:N}.xml","ProviderDocument",content);
    }
}

public sealed class QueueWorker(IServiceScopeFactory scopes,ILogger<QueueWorker> logger,OperationalLogs logs) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();await Recover(db);
                var heartbeat=await db.Settings.FindAsync(["Worker.LastHeartbeat"],stoppingToken);
                if(heartbeat==null){heartbeat=new AppSetting{Key="Worker.LastHeartbeat"};db.Settings.Add(heartbeat);}
                heartbeat.Value=DateTimeOffset.UtcNow.ToString("O");await db.SaveChangesAsync(stoppingToken);
                await SetStatus(db,"Claiming",null);
                await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,stoppingToken);
                var job=await db.Jobs.FromSqlRaw("SELECT TOP (1) * FROM Jobs WITH (UPDLOCK,READPAST,ROWLOCK) WHERE State='Ready' AND AvailableUtc<=SYSUTCDATETIME() ORDER BY AvailableUtc, Id").OrderBy(x=>x.AvailableUtc).ThenBy(x=>x.Id).FirstOrDefaultAsync(stoppingToken);
                if(job==null){await transaction.RollbackAsync(stoppingToken);await SetStatus(db,"Idle",null);await Task.Delay(2000,stoppingToken);continue;}
                job.State="Running";job.LeaseUtc=DateTimeOffset.UtcNow;await db.SaveChangesAsync(stoppingToken);await transaction.CommitAsync(stoppingToken);
                await SetStatus(db,"Processing",job);logs.Write("Information","Worker","JobStarted",job.Kind,job.Environment,job.Id,job.Kind=="Validate"?job.ReferenceId:null);
                try{await scope.ServiceProvider.GetRequiredService<Processing>().Run(job,stoppingToken);logs.Write("Information","Worker","JobCompleted",job.Kind,job.Environment,job.Id,job.Kind=="Validate"?job.ReferenceId:null);await SetStatus(db,"Idle",null);}
                catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested)
                {
                    db.ChangeTracker.Clear();var interrupted=await db.Jobs.SingleAsync(j=>j.Id==job.Id);interrupted.State="Ready";interrupted.AvailableUtc=DateTimeOffset.UtcNow;await db.SaveChangesAsync();throw;
                }
                catch(Exception ex)
                {
                    await ProcessingDiagnostics.Failure(db,job,ex,logs);await SetStatus(db,"Retrying",job,OperationalLogs.Redact(ex.Message));
                }
            }
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception ex){logs.Write("Error","Worker","WorkerLoopFailed",ex.GetType().Name+": "+ex.Message);logger.LogError("Worker unavailable: {Error}",OperationalLogs.Redact(ex.Message));try{using var statusScope=scopes.CreateScope();await SetStatus(statusScope.ServiceProvider.GetRequiredService<Database>(),"Error",null,OperationalLogs.Redact(ex.Message));}catch(Exception){}await Task.Delay(10000,stoppingToken);}
        }
    }
    private async Task SetStatus(Database db,string phase,WorkItem? job,string error="")
    {
        using var scope=scopes.CreateScope();var startup=scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();var (java,jar)=Validation.Paths(startup);var status=new Peppol.Contracts.WorkerStatus(phase,DateTimeOffset.UtcNow,job?.Id,job?.Kind??"",typeof(QueueWorker).Assembly.GetName().Version?.ToString()??"",Environment.MachineName,error,java,jar,File.Exists(java),File.Exists(jar),scope.ServiceProvider.GetRequiredService<Configuration>().ArchiveRoot);var entry=await db.Settings.FindAsync("Worker.Status");if(entry==null){entry=new AppSetting{Key="Worker.Status"};db.Settings.Add(entry);}entry.Value=JsonSerializer.Serialize(status);await db.SaveChangesAsync();
    }
    public static async Task Recover(Database db)
    {
        var deadline=DateTimeOffset.UtcNow.AddMinutes(-15);
        var stale=await db.Jobs.Where(x=>x.State=="Running"&&x.LeaseUtc<deadline).ToListAsync();
        foreach(var job in stale)
        {
            if(CompanyManagement.IsJob(job.Kind)&&await CompanyManagement.Recover(db,job))continue;
            if(job.Kind=="SmtpTest"){var test=await db.EmailTests.SingleAsync(x=>x.Id==job.ReferenceId);if(test.State=="Sending"){test.State="OutcomeUnknown";test.Error="SmtpOutcomeUnknown";test.CompletedUtc=DateTimeOffset.UtcNow;test.ActiveKey=null;db.Audit(null,"recovery","Email diagnostic result",test.Id+"; OutcomeUnknown",test.Environment);job.State="Done";continue;}}
            if(job.Kind is "Send" or "Email")
            {
                var a=await db.Attempts.SingleAsync(x=>x.Id==job.ReferenceId);
                if(a.Status=="Submitting"){a.Status="OutcomeUnknown";var d=await db.Documents.SingleAsync(x=>x.Id==a.DocumentId);d.State=DocumentState.OutcomeUnknown;db.Audit(d,"recovery","Interrupted submission","Delivery may have occurred. Automatic resend blocked.");job.State="Done";continue;}
            }
            job.State="Ready";job.AvailableUtc=DateTimeOffset.UtcNow;
        }
        if(stale.Count>0)await db.SaveChangesAsync();
    }
}
