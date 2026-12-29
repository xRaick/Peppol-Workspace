using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace Peppol.Infrastructure;
public static class Services
{
    public static IServiceCollection AddPeppol(this IServiceCollection services,IConfiguration config)
    {
        services.AddSingleton<OperationalLogs>();services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider,OperationalLogProvider>();
        services.AddDbContext<Database>(o=>o.UseSqlServer(config.GetConnectionString("Peppol")??"Server=.\\SQLEXPRESS;Database=Peppol;Integrated Security=true;Encrypt=true;TrustServerCertificate=false"));
        services.AddSingleton<HttpMessageHandler>(_=>new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
        services.AddScoped<InboxNotifications>();
        services.AddSingleton<ISmtpSessionFactory,SmtpSessionFactory>();services.AddScoped<SmtpDelivery>();services.AddScoped<EmailDiagnostics>();services.AddScoped<Partners>();services.AddScoped<Configuration>();services.AddScoped<Archive>();services.AddScoped<ReceivedAttachments>();services.AddScoped<Validation>();services.AddScoped<Digiteal>();services.AddScoped<Documents>();services.AddScoped<CompanyManagement>();services.AddScoped<Processing>();return services;
    }
}
