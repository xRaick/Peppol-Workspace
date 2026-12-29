using System.Net.Mail;
using MailKit.Net.Smtp;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class InboxNotifications(Database db,Configuration config,SmtpDelivery smtp,Archive archive,OperationalLogs logs)
{
    public const string Kind="NotifyInbox";
    public const string RecipientSetting="Notifications.Recipient";
    public static void Queue(Database db,StoredDocument document)=>db.Jobs.Add(new WorkItem{Environment=document.Environment,Kind=Kind,ReferenceId=document.Id});
    public async Task Run(WorkItem job)
    {
        await config.EnsureEnvironment(job.Environment);
        var document=await db.Documents.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment&&x.Direction=="Incoming");
        var rows=await db.InboxNotifications.Where(x=>x.DocumentId==document.Id&&x.Environment==job.Environment).OrderBy(x=>x.Mailbox).ToListAsync();
        foreach(var row in rows.Where(x=>x.State=="Sending")){row.State="OutcomeUnknown";row.Error="SMTP outcome unknown after interrupted submission. Automatic resend is blocked.";row.CompletedUtc=DateTimeOffset.UtcNow;}
        await db.SaveChangesAsync();
        var uncertain=rows.Any(row=>row.State=="OutcomeUnknown");
        if(uncertain||rows.Any(row=>row.State=="Accepted")||!await Enabled())
        {
            foreach(var row in rows.Where(row=>row.State=="Ready"))
                Cancel(row,"Inbox notifications are disabled or this document already had an attempted delivery.");
            await db.SaveChangesAsync();
            if(uncertain)throw new InvalidOperationException("An inbox notification has an unknown SMTP outcome. Automatic resend is blocked; review mail-server logs and Message-ID.");
            return;
        }
        if(rows.Count>0&&rows.All(row=>row.State!="Ready"))return;
        var mailbox=await Mailbox(job.Environment);
        var ready=rows.SingleOrDefault(row=>row.State=="Ready"&&string.Equals(row.Mailbox,mailbox,StringComparison.OrdinalIgnoreCase));
        foreach(var row in rows.Where(row=>row.State=="Ready"&&row!=ready))
            Cancel(row,"Recipient no longer matches the configured inbox notification mailbox.");
        if(ready==null&&rows.Count>0&&job.Environment==DeliveryEnvironment.Test)
        {
            await db.SaveChangesAsync();
            return;
        }
        var settings=await smtp.Settings();if(!MailboxAddress.TryParse(settings.Sender,out _))throw new InvalidOperationException("SmtpInvalidSender");
        if(ready==null)
        {
            var language=await config.Get("Notifications.Language","de");
            var content=Content(document,language);
            ready=rows.SingleOrDefault(row=>string.Equals(row.Mailbox,mailbox,StringComparison.OrdinalIgnoreCase));
            if(ready==null)
            {
                ready=new InboxNotification{DocumentId=document.Id,Environment=job.Environment,Mailbox=mailbox};
                db.InboxNotifications.Add(ready);
            }
            ready.State="Ready";ready.Error="";ready.CompletedUtc=null;
            ready.MessageId=MimeKit.Utils.MimeUtils.GenerateMessageId();
            ready.Subject=content.Subject;ready.Body=content.Body;
            db.Audit(document,"notifications","Inbox notifications queued",$"{mailbox}; {job.Environment}");
        }
        await db.SaveChangesAsync();
        await Send(job,document,ready,mailbox,settings);
    }

    private async Task<bool> Enabled()=>await config.Get("Notifications.InboxEnabled","false")=="true";
    private async Task<string> Mailbox(DeliveryEnvironment environment)=>environment==DeliveryEnvironment.Test
        ?Normalize(Safety.EmailRecipient(environment,"",await config.Get("Smtp.TestMailbox")))
        :Normalize(await config.Get(RecipientSetting));

    private static void Cancel(InboxNotification row,string reason)
    {
        row.State="Cancelled";row.Error=reason;row.CompletedUtc=DateTimeOffset.UtcNow;
    }

    private async Task Send(WorkItem job,StoredDocument document,InboxNotification row,string recipient,SmtpSettings settings)
    {
        var message=new MimeMessage();message.From.Add(MailboxAddress.Parse(settings.Sender));message.To.Add(MailboxAddress.Parse(recipient));message.MessageId=row.MessageId;message.Subject=row.Subject;message.Date=row.CreatedUtc;message.Body=new TextPart("plain"){Text=row.Body};
        var enteredSending=false;
        try
        {
            row.Host=settings.Host;row.Port=settings.Port;row.Sender=settings.Sender;
            row.Response=await smtp.Send(settings,message,async stage=>
            {
                job.LeaseUtc=DateTimeOffset.UtcNow;
                var heartbeat=await db.Settings.FindAsync("Worker.LastHeartbeat");if(heartbeat==null){heartbeat=new AppSetting{Key="Worker.LastHeartbeat"};db.Settings.Add(heartbeat);}heartbeat.Value=DateTimeOffset.UtcNow.ToString("O");
                if(stage!="Sending"){await db.SaveChangesAsync();return;}
                if(!await Enabled()||await Mailbox(job.Environment)!=recipient)
                    throw new InvalidOperationException("Inbox notification configuration changed before submission.");
                row.State="Sending";row.StartedUtc=DateTimeOffset.UtcNow;
                using var eml=new MemoryStream();await message.WriteToAsync(eml);row.ArtifactId=(await archive.Add(document,$"notification-{row.Id:N}-{Guid.NewGuid():N}.eml","InboxNotificationEmail",eml.ToArray())).Id;
                await db.SaveChangesAsync();enteredSending=true;
            });
            row.State="Accepted";row.Error="";row.CompletedUtc=DateTimeOffset.UtcNow;
            db.Audit(document,"notifications","Inbox notification accepted by mail server",$"{row.Id}; {row.Mailbox}; Message-ID: {row.MessageId}; {row.Response}");await db.SaveChangesAsync();
        }
        catch(Exception ex)
        {
            var unknown=enteredSending&&ex is not SmtpCommandException;row.State=unknown?"OutcomeUnknown":"Ready";row.Error=SmtpDelivery.Sanitize(ex.GetType().Name+": "+ex.Message,settings);if(unknown)row.CompletedUtc=DateTimeOffset.UtcNow;
            logs.Write("Error","Notifications",unknown?"InboxNotificationOutcomeUnknown":"InboxNotificationFailed",$"{row.Id}; {row.Mailbox}; Message-ID {row.MessageId}; {row.Error}",job.Environment,job.Id,document.Id,document.Number);await db.SaveChangesAsync();
            throw new InvalidOperationException(unknown?"An inbox notification has an unknown SMTP outcome. Automatic resend is blocked; review mail-server logs and Message-ID.":"Inbox notification email failed before confirmed SMTP acceptance. Review Notifications errors.");
        }
    }
    public static string Normalize(string value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Contains('\r')||value.Contains('\n'))
            throw new InvalidOperationException("InboxNotificationInvalidRecipient");
        value=value.Trim();
        if(value.Length>320||!MailAddress.TryCreate(value,out var mail)||mail.Address!=value||!value.Contains('@'))
            throw new InvalidOperationException("InboxNotificationInvalidRecipient");
        return mail.Address.ToLowerInvariant();
    }
    private static (string Subject,string Body) Content(StoredDocument document,string language)
    {
        var subject=language=="fr"?"Nouveau document Peppol reçu":language=="en"?"New Peppol document received":"Neues Peppol-Dokument im Posteingang";
        var instruction=language=="fr"?"Ouvrez Peppol Workspace > Posteingang pour consulter le document.":language=="en"?"Open Peppol Workspace > Inbox to review the document.":"Öffnen Sie Peppol Workspace > Posteingang, um das Dokument zu prüfen.";
        var test=document.Environment==DeliveryEnvironment.Test;
        var testNotice=language=="fr"?"TEST : cette notification est envoyée à la boîte de test.":language=="en"?"TEST: this notification is sent to the company test mailbox.":"TEST: Diese Benachrichtigung geht an das Firmentestpostfach.";
        var footer=language=="fr"?"Sans facture jointe. Cette notification ne confirme ni paiement ni acceptation commerciale.":language=="en"?"No invoice attachments. This notification does not confirm payment or business acceptance.":"Ohne Rechnungsanhänge. Diese Benachrichtigung bestätigt weder Zahlung noch fachliche Annahme.";
        var number=document.Number.Replace('\r',' ').Replace('\n',' ');if(number.Length>200)number=number[..200];
        return ((test?"[TEST] ":"")+subject+" · "+number,$"{instruction}\n\n{document.Number}\n{document.Party}\n{document.Amount:0.00} {document.Currency}\nUTC: {document.CreatedUtc:O}\nID: {document.Id}\n"+(test?"\n"+testNotice+"\n":"")+"\n"+footer);
    }
}
