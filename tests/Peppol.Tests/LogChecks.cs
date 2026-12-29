using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class LogChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"logs-"+Guid.NewGuid().ToString("N")),"","");using var admin=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});admin.DefaultRequestHeaders.Add("X-Test-Admin","true");admin.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");using var user=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        var id=Guid.NewGuid();var jobId=Guid.NewGuid();
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<Database>();db.Documents.Add(new StoredDocument{Id=id,Number="STALLED-001",OriginalHash="stalled",State=DocumentState.Imported});db.Jobs.Add(new WorkItem{Id=jobId,Kind="Validate",ReferenceId=id,Failures=1,Error="IOException: archive access denied; password=top-secret",AvailableUtc=DateTimeOffset.UtcNow.AddMinutes(1)});db.Jobs.Add(new WorkItem{Kind="SmtpTest",State="Done",ReferenceId=Guid.NewGuid()});db.Settings.Add(new AppSetting{Key="Worker.LastHeartbeat",Value=DateTimeOffset.UtcNow.ToString("O")});await db.SaveChangesAsync();var logs=scope.ServiceProvider.GetRequiredService<OperationalLogs>();logs.Write("Error","Worker","JobFailed","password=top-secret; Authorization: Basic abc123",DeliveryEnvironment.Test,jobId,id,"STALLED-001");logs.Write("Error","Worker","JobFailed","Live event must be isolated",DeliveryEnvironment.Live,Guid.NewGuid(),Guid.NewGuid(),"LIVE-001");logs.Write("Warning","Worker","WorkerLoopFailed","Queue SELECT permission denied");
        }
        async Task<T> Get<T>(string path){var response=await admin.GetAsync("/api/"+path);if(response.StatusCode!=HttpStatusCode.OK)throw new Exception(await response.Content.ReadAsStringAsync());return (await response.Content.ReadFromJsonAsync<T>(Peppol.Desktop.ApiClient.Json))!;}
        await check("operational logs jobs and exports are administrator-only",async()=>{foreach(var path in new[]{"admin/logs","admin/processing/jobs","admin/logs/export"})Equal(HttpStatusCode.Forbidden,(await user.GetAsync("/api/"+path)).StatusCode);});
        await check("logs isolate Test and Live and redact credential-like values",async()=>{var page=await Get<OperationalLogPage>("admin/logs?level=Error");True(page.Items.Any(x=>x.DocumentId==id));True(page.Items.All(x=>x.Environment!=DeliveryEnvironment.Live));var json=System.Text.Json.JsonSerializer.Serialize(page);True(!json.Contains("top-secret")&&!json.Contains("abc123"));True(page.LastHeartbeatUtc!=null);});
        await check("log search document filter and pagination produce stable totals",async()=>{var page=await Get<OperationalLogPage>("admin/logs?search=STALLED-001&documentId="+id);Equal(1,page.TotalCount);Equal(0,(await Get<OperationalLogPage>("admin/logs?search=STALLED-001&skip=100")).Items.Count);Equal(HttpStatusCode.BadRequest,(await admin.GetAsync("/api/admin/logs?from=2026-01-01&until=2026-10-23")).StatusCode);});
        await check("recent heartbeat can coexist with visible validation retry errors",async()=>{var page=await Get<ProcessingJobPage>("admin/processing/jobs?state=Retrying&documentId="+id);Equal(1,page.TotalCount);var job=page.Items.Single();Equal("Validate",job.Kind);Equal("STALLED-001",job.DocumentNumber);True(job.Error.Contains("access denied")&&!job.Error.Contains("top-secret"));Equal(1,job.Failures);});
        await check("job view covers diagnostic jobs without inventing a document",async()=>{var page=await Get<ProcessingJobPage>("admin/processing/jobs?state=Done");True(page.Items.Any(j=>j.Kind=="SmtpTest"&&j.DocumentId==null));});
        await check("stalled validation status says retry scheduled instead of actively validating",async()=>{var page=await Get<DocumentPage>("documents/page?ids="+id);Equal("ValidationRetry",page.Items.Single().ProcessingStatus);});
        await check("exhausted validation retries become NeedsAttention and retain failure history",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var job=(await db.Jobs.FindAsync(jobId))!;job.Failures=7;await db.SaveChangesAsync();await ProcessingDiagnostics.Failure(db,job,new IOException("Archive access denied; pwd=do-not-expose"),scope.ServiceProvider.GetRequiredService<OperationalLogs>());var doc=await db.Documents.FindAsync(id);Equal(DocumentState.NeedsAttention,doc!.State);Equal("Failed",(await db.Jobs.FindAsync(jobId))!.State);True(!scope.ServiceProvider.GetRequiredService<OperationalLogs>().Read(DeliveryEnvironment.Test,DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddMinutes(1),null,null,id).Any(x=>x.Details.Contains("do-not-expose")));
        });
        await check("administrator retry of failed validation restores queued processing without sending",async()=>{Equal(HttpStatusCode.OK,(await admin.PostAsJsonAsync("/api/admin/jobs/"+jobId+"/retry",new{})).StatusCode);using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Equal(DocumentState.Imported,(await db.Documents.FindAsync(id))!.State);Equal(0,await db.Attempts.CountAsync());});
        await check("operational log export is valid JSON and contains no secrets",async()=>{var response=await admin.GetAsync("/api/admin/logs/export?documentId="+id);Equal(HttpStatusCode.OK,response.StatusCode);using var json=System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());True(json.RootElement.GetArrayLength()>=2);True(!json.RootElement.ToString().Contains("top-secret"));});
        await check("email-test API failure exposes a log reference without exposing stored credentials",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();foreach(var pair in new Dictionary<string,string>{{"Smtp.Host","mail.company.example"},{"Smtp.Username","configured-user"},{"Smtp.Password","dpapi:AAAAAA=="},{"Smtp.From","sender@company.example"}})db.Settings.Add(new AppSetting{Key=pair.Key,Value=pair.Value});await db.SaveChangesAsync();
            var response=await admin.PostAsJsonAsync("/api/admin/email-tests",new StartEmailTest(Guid.NewGuid()));Equal(HttpStatusCode.InternalServerError,response.StatusCode);using var json=System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());Equal("SmtpSecretUnreadable",json.RootElement.GetProperty("message").GetString());var reference=json.RootElement.GetProperty("reference").GetString();True(!string.IsNullOrEmpty(reference));var page=await Get<OperationalLogPage>("admin/logs?search="+reference);True(page.Items.Any(x=>x.Details.Contains(reference!)));True(!System.Text.Json.JsonSerializer.Serialize(page).Contains("AAAAAA=="));
        });
        await check("unauthenticated relay does not read an obsolete stored SMTP password",async()=>{using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();(await db.Settings.FindAsync("Smtp.Username"))!.Value="";await db.SaveChangesAsync();Equal(HttpStatusCode.Accepted,(await admin.PostAsJsonAsync("/api/admin/email-tests",new StartEmailTest(Guid.NewGuid()))).StatusCode);});
        await check("processing diagnostics query translates for SQL Server",()=>{using var db=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=not-connected;Database=Peppol;Integrated Security=true").Options);var sql=ProcessingDiagnostics.JobQuery(db,DeliveryEnvironment.Test,"Retrying","STALLED",null).Take(100).ToQueryString();True(sql.Contains("LEFT JOIN")&&sql.Contains("Artifacts"));var (java,jar)=Validation.Paths(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());True(Path.IsPathFullyQualified(java)&&Path.IsPathFullyQualified(jar));return Task.CompletedTask;});
    }
    private static void True(bool value){if(!value)throw new Exception("Log assertion failed.");}
    private static void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}; got {actual}.");}
}
