using Microsoft.EntityFrameworkCore;
using MimeKit;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class EmailDiagnostics(Database db,Configuration config,SmtpDelivery smtp,OperationalLogs? logs=null)
{
    public async Task<EmailTestView> Start(Guid requestId,string actor,DeliveryEnvironment? expected=null)
    {
        if(requestId==Guid.Empty)throw new InvalidOperationException("Supply a request identifier.");var env=await config.Current();if(expected!=null&&expected!=env)throw new InvalidOperationException("Environment changed. Refresh before starting an email test.");
        var existing=await db.EmailTests.SingleOrDefaultAsync(x=>x.Id==requestId&&x.Environment==env);if(existing!=null)return existing.View();
        existing=await db.EmailTests.SingleOrDefaultAsync(x=>x.ActiveKey==env.ToString());if(existing!=null)return existing.View();
        var settings=await smtp.Settings();if(!MailboxAddress.TryParse(settings.Sender,out _))throw new InvalidOperationException("SmtpInvalidSender");_=Safety.EmailRecipient(DeliveryEnvironment.Test,"",settings.TestMailbox);
        var test=new EmailTest{Id=requestId,Environment=env,Actor=actor,ActiveKey=env.ToString()};db.EmailTests.Add(test);db.Jobs.Add(new WorkItem{Environment=env,Kind="SmtpTest",ReferenceId=test.Id});db.Audit(null,actor,"Email diagnostic requested",test.Id.ToString(),env);
        try{await db.SaveChangesAsync();}catch(DbUpdateException){db.ChangeTracker.Clear();existing=await db.EmailTests.FirstOrDefaultAsync(x=>(x.Id==requestId&&x.Environment==env)||x.ActiveKey==env.ToString());if(existing==null)throw;return existing.View();}
        return test.View();
    }
    public async Task Run(WorkItem job)
    {
        var test=await db.EmailTests.SingleAsync(x=>x.Id==job.ReferenceId&&x.Environment==job.Environment);
        if(test.State=="Sending"){await Complete(test,"OutcomeUnknown","SmtpOutcomeUnknown");return;}
        if(test.CompletedUtc!=null)return;
        SmtpSettings? settings=null;
        void LogFailure(Exception ex)=>logs?.Write("Error","SMTP","SmtpDiagnosticFailed",$"Diagnostic {test.Id}; {test.Host}:{test.Port}; {test.State}; {ex.GetType().Name}: "+(settings==null?ex.Message:SmtpDelivery.Sanitize(ex.Message,settings)),test.Environment,job.Id);
        try
        {
            settings=await smtp.Settings();test.Host=settings.Host;test.Port=settings.Port;test.Sender=settings.Sender;test.Mailbox=Safety.EmailRecipient(DeliveryEnvironment.Test,"",settings.TestMailbox);
            var message=new MimeMessage();message.From.Add(MailboxAddress.Parse(settings.Sender));message.To.Add(MailboxAddress.Parse(test.Mailbox));message.Subject="[TEST] Peppol Workspace — SMTP diagnostic";message.MessageId=MimeKit.Utils.MimeUtils.GenerateMessageId();message.Date=DateTimeOffset.UtcNow;message.Body=new TextPart("plain"){Text=$"Peppol Workspace email test. No invoice is attached.\nRequested by: {test.Actor}\nUTC: {test.RequestedUtc:O}\nDiagnostic: {test.Id}\nPlease confirm arrival in the company test mailbox."};test.MessageId=message.MessageId;
            test.Response=await smtp.Send(settings,message,async stage=>{test.State=stage;await db.SaveChangesAsync();});await Complete(test,"Accepted","");
        }
        catch(MailKit.Net.Smtp.SmtpCommandException ex){LogFailure(ex);await Complete(test,"Failed","SmtpSubmissionRejected");}
        catch(Exception ex)
        {
            LogFailure(ex);
            var error=test.State=="Sending"?"SmtpOutcomeUnknown":test.State=="Authenticating"?"SmtpAuthenticationFailed":"SmtpConnectionFailed";
            await Complete(test,test.State=="Sending"?"OutcomeUnknown":"Failed",error);
        }
    }
    private async Task Complete(EmailTest test,string state,string error)
    {
        test.State=state;test.Error=error;test.ActiveKey=null;test.CompletedUtc=DateTimeOffset.UtcNow;db.Audit(null,test.Actor,"Email diagnostic result",$"{test.Id}; {state}; Message-ID: {test.MessageId}; {test.Response}; {error}",test.Environment);await db.SaveChangesAsync();
    }
}
