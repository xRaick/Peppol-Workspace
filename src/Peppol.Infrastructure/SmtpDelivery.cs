using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
namespace Peppol.Infrastructure;

public record SmtpSettings(string Host,int Port,string Username,string Password,string Sender,string TestMailbox);
public interface ISmtpSession:IDisposable
{
    Task Connect(string host,int port);
    Task Authenticate(string username,string password);
    Task<string> Send(MimeMessage message);
    Task Disconnect();
}
public interface ISmtpSessionFactory { ISmtpSession Create(); }
public sealed class SmtpSessionFactory:ISmtpSessionFactory
{
    public ISmtpSession Create()=>new Session();
    private sealed class Session:ISmtpSession
    {
        private readonly SmtpClient client=new(){Timeout=30000};
        public Task Connect(string host,int port)=>client.ConnectAsync(host,port,port==465?SecureSocketOptions.SslOnConnect:SecureSocketOptions.StartTls);
        public Task Authenticate(string username,string password)=>client.AuthenticateAsync(username,password);
        public Task<string> Send(MimeMessage message)=>client.SendAsync(message);
        public async Task Disconnect(){if(client.IsConnected)await client.DisconnectAsync(true);}
        public void Dispose()=>client.Dispose();
    }
}
public sealed class SmtpDelivery(Configuration config,ISmtpSessionFactory sessions)
{
    public async Task<SmtpSettings> Settings()
    {
        var host=await config.Get("Smtp.Host");if(string.IsNullOrWhiteSpace(host))throw new InvalidOperationException("SmtpNotConfigured");
        if(!int.TryParse(await config.Get("Smtp.Port","587"),out var port)||port<1||port>65535)throw new InvalidOperationException("SmtpInvalidPort");
        var username=await config.Get("Smtp.Username");return new(host,port,username,username.Length==0?"":await config.Get("Smtp.Password"),await config.Get("Smtp.From"),await config.Get("Smtp.TestMailbox"));
    }
    public async Task<string> Send(SmtpSettings settings,MimeMessage message,Func<string,Task> progress)
    {
        using var smtp=sessions.Create();await progress("Connecting");await smtp.Connect(settings.Host,settings.Port);
        if(settings.Username.Length>0){await progress("Authenticating");await smtp.Authenticate(settings.Username,settings.Password);}
        await progress("Sending");var result=await smtp.Send(message);
        // SMTP acceptance is decisive even if QUIT or closing the socket subsequently fails.
        try{await smtp.Disconnect();}catch(Exception){}
        return Sanitize(result,settings);
    }
    public static string Sanitize(string text,SmtpSettings settings)
    {
        if(settings.Password.Length>0)text=text.Replace(settings.Password,"[redacted]",StringComparison.Ordinal);
        return text.Length>4000?text[..4000]:text;
    }
}
