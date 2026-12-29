using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Peppol.Core;
namespace Peppol.Infrastructure;

public record RuleIssue(string Severity,string Code,string Message,string Location);
public record RuleReport(bool Valid,string RuleVersion,List<RuleIssue> Issues,string Source="",string SourceSha256="");
public sealed class Validation(IConfiguration config)
{
    public static (string Java,string Jar) Paths(IConfiguration config)=>(Path.GetFullPath(config["Validation:Java"]??Path.Combine("validation","runtime","bin","java.exe"),AppContext.BaseDirectory),Path.GetFullPath(config["Validation:Jar"]??Path.Combine("validation","validator.jar"),AppContext.BaseDirectory));
    public async Task<RuleReport> Run(byte[] bytes,CancellationToken token=default)
    {
        _=Ubl.Root(Ubl.Parse(bytes));
        var (java,jar)=Paths(config);
        if(!File.Exists(java)||!File.Exists(jar))throw new InvalidOperationException("The Peppol validation engine is not installed. Ask your administrator to install the server validation bundle.");
        var start=new ProcessStartInfo(java){RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,UseShellExecute=false};
        start.ArgumentList.Add("-jar");start.ArgumentList.Add(jar);
        using var process=Process.Start(start)??throw new InvalidOperationException("Cannot start validation engine.");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromMinutes(2));
        var stdout=process.StandardOutput.ReadToEndAsync(deadline.Token);var stderr=process.StandardError.ReadToEndAsync(deadline.Token);
        try
        {
            await process.StandardInput.WriteAsync(Convert.ToBase64String(bytes).AsMemory(),deadline.Token);process.StandardInput.Close();await process.WaitForExitAsync(deadline.Token);
            var result=await stdout;var error=await stderr;
            if(process.ExitCode!=0)throw new InvalidOperationException("Validation engine failed: "+error[..Math.Min(error.Length,1000)]);
            return JsonSerializer.Deserialize<RuleReport>(result,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Empty validation response.");
        }
        catch(OperationCanceledException)when(!token.IsCancellationRequested){throw new TimeoutException("The local validation engine exceeded its two-minute deadline. Check the worker logs and validation installation.");}
        finally{if(!process.HasExited)process.Kill(true);}
    }
}
