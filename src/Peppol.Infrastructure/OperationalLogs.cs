using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Peppol.Contracts;
namespace Peppol.Infrastructure;

public sealed class OperationalLogs(IConfiguration config)
{
    private static readonly object Gate=new();
    public string Root=>Path.GetFullPath(config["Operations:Root"]??Path.Combine(config["Archive:Root"]??Path.Combine(AppContext.BaseDirectory,"archive"),"operations"));
    public string LastWriteError {get;private set;}="";
    public static string Redact(string? text)
    {
        text??="";
        text=Regex.Replace(text,@"(?i)\b(Basic|Bearer)\s+[A-Za-z0-9+/_.=\-]+","$1 [redacted]");
        text=Regex.Replace(text,@"(?i)(password|pwd|secret|authorization|api[-_]?key)\s*[:=]\s*(?:""[^""]*""|'[^']*'|[^;\s,}]+)","$1=[redacted]");
        return text.Length>12000?text[..12000]+" [truncated]":text;
    }
    public void Write(string level,string component,string message,string details="",DeliveryEnvironment? environment=null,Guid? jobId=null,Guid? documentId=null,string number="")
    {
        var entry=new OperationLog(Guid.NewGuid(),DateTimeOffset.UtcNow,level,component,Redact(message),Redact(details),environment,jobId,documentId,Redact(number));
        try
        {
            lock(Gate)
            {
                var folder=Path.Combine(Root,environment?.ToString()??"Global");Directory.CreateDirectory(folder);var path=Path.Combine(folder,entry.TimestampUtc.ToString("yyyy-MM-dd")+".jsonl");
                for(var attempt=0;;attempt++)try{using var file=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read);var data=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry)+"\n");file.Write(data);file.Flush();break;}catch(IOException)when(attempt<4){Thread.Sleep(20);}
            }
            LastWriteError="";
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException)
        {LastWriteError=ex.GetType().Name;Console.Error.WriteLine("Peppol operational log unavailable: "+Redact(ex.Message));}
    }
    public IReadOnlyList<OperationLog> Read(DeliveryEnvironment environment,DateTimeOffset from,DateTimeOffset until,string? level,string? search,Guid? documentId)
    {
        if(until<=from||until-from>TimeSpan.FromDays(31))throw new InvalidOperationException("Choose a log date range of up to 31 days.");
        var rows=new List<OperationLog>();
        foreach(var name in new[]{"Global",environment.ToString()})
        {
            var folder=Path.Combine(Root,name);if(!Directory.Exists(folder))continue;
            foreach(var path in Directory.EnumerateFiles(folder,"*.jsonl").Order())
            {
                if(!DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(path),"yyyy-MM-dd",out var day)||day<DateOnly.FromDateTime(from.UtcDateTime.Date)||day>DateOnly.FromDateTime(until.UtcDateTime.Date))continue;
                using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);using var reader=new StreamReader(input);
                while(reader.ReadLine() is{} line)
                {
                    OperationLog? entry;try{entry=JsonSerializer.Deserialize<OperationLog>(line);}catch(JsonException){continue;}
                    if(entry==null||entry.TimestampUtc<from||entry.TimestampUtc>=until||(entry.Environment!=null&&entry.Environment!=environment)||(documentId!=null&&entry.DocumentId!=documentId))continue;
                    if(!string.IsNullOrWhiteSpace(level)&&(level=="Problems"?entry.Level is not("Error" or "Warning"):entry.Level!=level))continue;
                    if(!string.IsNullOrWhiteSpace(search)&&!(entry.Message+" "+entry.Details+" "+entry.DocumentNumber+" "+entry.JobId+" "+entry.Component).Contains(search,StringComparison.OrdinalIgnoreCase))continue;
                    rows.Add(entry with{Details=Redact(entry.Details),Message=Redact(entry.Message)});
                }
            }
        }
        return rows.OrderByDescending(x=>x.TimestampUtc).ThenBy(x=>x.Id).ToArray();
    }
}
public sealed class OperationalLogProvider(OperationalLogs logs):ILoggerProvider
{
    public ILogger CreateLogger(string categoryName)=>new Sink(logs,categoryName);
    public void Dispose(){}
    private sealed class Sink(OperationalLogs logs,string category):ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)where TState:notnull=>null;
        public bool IsEnabled(LogLevel level)=>level>=LogLevel.Warning&&!category.EndsWith("QueueWorker",StringComparison.Ordinal);
        public void Log<TState>(LogLevel level,EventId id,TState state,Exception? exception,Func<TState,Exception?,string> formatter)
        {if(IsEnabled(level))logs.Write(level>=LogLevel.Error?"Error":"Warning",category,level>=LogLevel.Error?"RuntimeError":"RuntimeWarning",formatter(state,exception)+(exception==null?"":"\n"+exception.GetType().Name+": "+exception.Message));}
    }
}
