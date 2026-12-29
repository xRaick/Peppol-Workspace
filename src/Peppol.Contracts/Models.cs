namespace Peppol.Contracts;

public enum DeliveryEnvironment { Test, Live }
public enum DocumentState { Imported, Invalid, Ready, RecipientMissing, UnsupportedRecipient, Queued, Submitting, Submitted, Delivered, Rejected, OutcomeUnknown, EmailQueued, EmailAccepted, Received, NeedsAttention, Deleted }
public record SessionInfo(string Name, bool IsAdmin, DeliveryEnvironment Environment,bool RecipientSimulation=false,string ServerVersion="");
public record DashboardActivity(Guid DocumentId,string Number,string Party,string Action,DateTimeOffset TimestampUtc);
public record DashboardView(int PendingOutgoing,int ReceivedLast30Days,int DeliveredLast30Days,int NeedsAttention,DateTimeOffset SinceUtc,IReadOnlyList<DashboardActivity> Activity);
public record DocumentPage(IReadOnlyList<DocumentView> Items,int TotalCount,int Skip,int Take,bool HasMore);
public record DocumentView(Guid Id, string Number, string Party, decimal Amount, string Currency, string Direction, string Kind, DocumentState State, DeliveryEnvironment Environment, DateTimeOffset CreatedUtc, bool RequiresPeppol, string Sender, string Recipient, string BuyerReference, string OrderReference, string BusinessStatus = "", string DeliveryChannel = "", string ProcessingStatus = "",bool LookupSimulated=false,bool InboxProcessed=false);
public record InboxProcessingUpdate(bool? Processed);
public record XmlCorrectionChange(string Rule,string Field,string Before,string After,string BeforeXml,string AfterXml);
public record XmlCorrectionReview(string SourceSha256,string CorrectedSha256,IReadOnlyList<XmlCorrectionChange> Changes,string Notice="");
public record XmlCorrectionApproval(bool Confirmed,string SourceSha256,string CorrectedSha256);
public record ArtifactView(Guid Id, string Name, string Kind, string Sha256, long Length);
public record EmbeddedDocumentView(int Index,string Name,string OriginalName,string MimeCode,string Description,string Reference,long Length,string Sha256,string Error="")
{
    public bool Downloadable=>Error.Length==0;
}
public record EmbeddedDocumentsView(Guid SourceId,string SourceSha256,IReadOnlyList<EmbeddedDocumentView> Items,string Warning="");
public record PdfRenderingRequest(string Language="de");
public record HistoryView(DateTimeOffset TimestampUtc, string Actor, string Action, string Details);
public record DocumentDetail(DocumentView Document, IReadOnlyList<ArtifactView> Artifacts, IReadOnlyList<HistoryView> History, string Preview, string Validation, bool PartnerPeppolOnly = false, InvoicePreview? Invoice = null, string PreviewIssue = "",bool CanDelete=false,bool RecipientSimulation=false,bool CanAttachPdf=false,bool CanRepairXml=false,string PartnerInvoiceEmail="",bool? ValidationPending=null);
public record InvoiceParty(string Name,string Identifier,string Vat,string Address,string Contact,string Email="");
public record InvoiceLine(string Number,string Description,string Quantity,string Unit,string Price,string Net,string VatRate,string PriceBaseQuantity="",string PriceBaseUnit="");
public record InvoiceField(string Label,string Value);
public record InvoicePreview(string Number,string Kind,string IssueDate,string DueDate,string Currency,InvoiceParty Supplier,InvoiceParty Customer,IReadOnlyList<InvoiceField> References,IReadOnlyList<InvoiceLine> Lines,IReadOnlyList<InvoiceField> Totals,IReadOnlyList<InvoiceField> Payment,IReadOnlyList<string> Notes);
public record PartnerView(string Identifier,string Name,int Outgoing,int Incoming,int Pending,int Attention,DateTimeOffset LastActivityUtc,bool PeppolOnly,string InvoiceEmail="");
public record PartnerPage(IReadOnlyList<PartnerView> Items,int TotalCount,int Skip,int Take,bool HasMore);
public record PartnerPolicyUpdate(bool PeppolOnly,DeliveryEnvironment? Environment = null,string? InvoiceEmail=null);
public record PartnerInvoiceEmailUpdate(string? InvoiceEmail,DeliveryEnvironment? Environment);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public record StartEmailTest(Guid RequestId,DeliveryEnvironment? Environment = null);
public record EmailTestView(Guid Id,DeliveryEnvironment Environment,string State,string Host,int Port,string Sender,string Mailbox,string MessageId,string Response,string Error,DateTimeOffset RequestedUtc,DateTimeOffset? CompletedUtc);
public record ImportResult(Guid Id, bool Duplicate, string Message);
public record ActionResult(string Message);
public record DigitealTestResult(string Outcome,int? HttpStatus);
public record CompanyProfile(string Identifier,string Name,string CountryCode,string FirstName,string LastName,string Email,string Phone,string Language,string Website,string AdditionalInfo);
public record CompanyRegistration(DeliveryEnvironment Environment,string Identifier,string State,int HttpStatus,string Name,string Details,DateTimeOffset CheckedUtc,string ProfileHash);
public record CompanySetupRequest(Guid RequestId,DeliveryEnvironment Environment,bool Confirmed,string ProfileHash);
public record CompanySetupOperation(Guid Id,DeliveryEnvironment Environment,string Kind,string State,string Message,int? HttpStatus,string Details,DateTimeOffset RequestedUtc);
public record WebhookStatus(DeliveryEnvironment Environment,string Login,IReadOnlyList<WebhookSubscription> Subscriptions);
public record WebhookSubscription(string Type,string Url);
public record WebhookApproval(bool Confirmed,DeliveryEnvironment? Environment=null);
public record EmailDocumentSummary(string Number,string Kind,decimal Amount,string Currency,string Customer,string Identifier,string OriginalEmail,[property:System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))] DeliveryEnvironment Environment,string StoredInvoiceEmail="");
public record EmailDraft(string To, string Subject, string Body, IReadOnlyList<ArtifactView> Attachments,bool LookupSimulated=false,EmailDocumentSummary? Document=null,string AttachmentFingerprint="",bool CanAttachPdf=true);
public record EmailApproval(string To, string Subject, string Body, bool Confirmed,IReadOnlyList<Guid>? AttachmentIds=null,string AttachmentFingerprint="",bool ConfirmedWithoutPdf=false,string? ExpectedInvoiceEmail=null);
public record SendApproval(bool Confirmed,Guid? TransmissionId=null,string TransmissionSha256="");
public record DeleteApproval(bool Confirmed);
public record ResendApproval(bool Confirmed, string Reason);
public record SettingsUpdate(Dictionary<string,string> Values, bool ConfirmLive = false);
public record HealthView(bool Database, bool Storage, int PendingJobs, int FailedJobs, DateTimeOffset? LastWebhookUtc, long FreeBytes, string Validator, DateTimeOffset? LastWorkerUtc, bool WorkerAlive);
public record OperationLog(Guid Id,DateTimeOffset TimestampUtc,string Level,string Component,string Message,string Details,DeliveryEnvironment? Environment,Guid? JobId,Guid? DocumentId,string DocumentNumber);
public record WorkerStatus(string Phase,DateTimeOffset UpdatedUtc,Guid? JobId,string JobKind,string Version,string Host,string Error,string JavaPath,string JarPath,bool JavaExists,bool JarExists,string ArchiveRoot = "");
public record ProcessingJob(Guid Id,string Kind,string State,int Failures,DateTimeOffset AvailableUtc,DateTimeOffset? StartedUtc,string Error,Guid? DocumentId,string DocumentNumber);
public record ProcessingJobPage(IReadOnlyList<ProcessingJob> Items,int TotalCount,int Skip,int Take,bool HasMore);
public record OperationalLogPage(IReadOnlyList<OperationLog> Items,int TotalCount,int Skip,int Take,bool HasMore,DateTimeOffset? LastHeartbeatUtc,WorkerStatus? Worker,bool LogStorageAvailable,string ServerArchiveRoot = "");
