using Peppol.Contracts;
namespace Peppol.Core;

public sealed class StoredDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DeliveryEnvironment Environment { get; set; }
    public string Direction { get; set; } = "Outgoing";
    public string Number { get; set; } = "";
    public string Party { get; set; } = "";
    public string Kind { get; set; } = "Unknown";
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "";
    public string Sender { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string BuyerReference { get; set; } = "";
    public string OrderReference { get; set; } = "";
    public string OriginalHash { get; set; } = "";
    public string DocumentType { get; set; } = "";
    public string Process { get; set; } = "";
    public string Validation { get; set; } = "";
    public string BusinessStatus { get; set; } = "";
    public string Preview { get; set; } = "";
    public bool RequiresPeppol { get; set; }
    public DocumentState State { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public byte[] Version { get; set; } = [];
    public bool InboxProcessed { get; set; }
    public DocumentView View() => new(Id,Number,Party,Amount,Currency,Direction,Kind,State,Environment,CreatedUtc,RequiresPeppol,Sender,Recipient,BuyerReference,OrderReference,BusinessStatus,InboxProcessed:InboxProcessed);
}
public sealed class Artifact
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Key { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Length { get; set; }
    public ArtifactView View() => new(Id,Name,Kind,Sha256,Length);
}
public sealed class AuditEvent
{
    public long Id { get; set; }
    public Guid? DocumentId { get; set; }
    public DeliveryEnvironment Environment { get; set; }
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
}
public sealed class SendAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DocumentId { get; set; }
    public DeliveryEnvironment Environment { get; set; }
    public string Channel { get; set; } = "Peppol";
    public string OperationId { get; set; } = "";
    public string ProviderDocumentId { get; set; } = "";
    public string Status { get; set; } = "Queued";
    public string? ActiveKey { get; set; }
    public string? Payload { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class WorkItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DeliveryEnvironment Environment { get; set; }
    public string Kind { get; set; } = "";
    public Guid ReferenceId { get; set; }
    public string State { get; set; } = "Ready";
    public int Failures { get; set; }
    public DateTimeOffset AvailableUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LeaseUtc { get; set; }
    public string Error { get; set; } = "";
}
public sealed class InboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DeliveryEnvironment Environment { get; set; }
    public string Hash { get; set; } = "";
    public string Payload { get; set; } = "";
    public string RawKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public Guid? DocumentId { get; set; }
    public DateTimeOffset ReceivedUtc { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
public sealed class InboxNotification
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid DocumentId {get;set;}
    public DeliveryEnvironment Environment {get;set;}
    public string Mailbox {get;set;}="";
    public string State {get;set;}="Ready";
    public string AudienceGroup {get;set;}="";
    public string MessageId {get;set;}="";
    public string Subject {get;set;}="";
    public string Body {get;set;}="";
    public string Sender {get;set;}="";
    public string Host {get;set;}="";
    public int Port {get;set;}
    public string Response {get;set;}="";
    public string Error {get;set;}="";
    public Guid? ArtifactId {get;set;}
    public DateTimeOffset CreatedUtc {get;set;}=DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedUtc {get;set;}
    public DateTimeOffset? CompletedUtc {get;set;}
}
public sealed class PartnerPolicy
{
    public DeliveryEnvironment Environment {get;set;}
    public string Identifier {get;set;}="";
    public bool PeppolOnly {get;set;}
    public string InvoiceEmail {get;set;}="";
}
public sealed class EmailTest
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public DeliveryEnvironment Environment {get;set;}
    public string? ActiveKey {get;set;}
    public string Actor {get;set;}="";
    public string State {get;set;}="Queued";
    public string Host {get;set;}="";
    public int Port {get;set;}
    public string Sender {get;set;}="";
    public string Mailbox {get;set;}="";
    public string MessageId {get;set;}="";
    public string Response {get;set;}="";
    public string Error {get;set;}="";
    public DateTimeOffset RequestedUtc {get;set;}=DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedUtc {get;set;}
    public EmailTestView View()=>new(Id,Environment,State,Host,Port,Sender,Mailbox,MessageId,Response,Error,RequestedUtc,CompletedUtc);
}
