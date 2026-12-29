using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Peppol.Infrastructure;
var builder=Host.CreateApplicationBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json",true,true);
builder.Services.AddWindowsService(options=>options.ServiceName="PeppolProcessor");
builder.Services.AddPeppol(builder.Configuration);builder.Services.AddHostedService<QueueWorker>();var host=builder.Build();host.Services.GetRequiredService<OperationalLogs>().Write("Information","Worker","ServiceStarted",typeof(OperationalLogs).Assembly.GetName().Version?.ToString()??"");await host.RunAsync();
