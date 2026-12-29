using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public static class ProcessingDiagnostics
{
    public static async Task<OperationalLogPage> Logs(Database db,Configuration config,OperationalLogs logs,DateTimeOffset? from,DateTimeOffset? until,string? level,string? search,Guid? documentId,int skip)
    {
        var end=until??DateTimeOffset.UtcNow.AddMinutes(1);var start=from??end.AddDays(-7);var rows=logs.Read(await config.Current(),start,end,level,search,documentId);var heartbeat=await config.Get("Worker.LastHeartbeat");DateTimeOffset? last=DateTimeOffset.TryParse(heartbeat,out var parsed)?parsed:null;WorkerStatus? status=null;
        try{status=JsonSerializer.Deserialize<WorkerStatus>(await config.Get("Worker.Status","null"));}catch(JsonException){}
        skip=Math.Max(0,skip);return new(rows.Skip(skip).Take(100).ToArray(),rows.Count,skip,100,skip+100<rows.Count,last,status,Directory.Exists(logs.Root)&&logs.LastWriteError.Length==0,config.ArchiveRoot);
    }
    public static IQueryable<ProcessingJob> JobQuery(Database db,DeliveryEnvironment env,string? state,string? search,Guid? documentId)
    {
        var query=from j in db.Jobs.AsNoTracking().Where(j=>j.Environment==env)
                  join a in db.Attempts on j.ReferenceId equals a.Id into attempts from a in attempts.DefaultIfEmpty()
                  join i in db.Inbox on j.ReferenceId equals i.Id into inbox from i in inbox.DefaultIfEmpty()
                  join d in db.Documents on (j.Kind=="Validate"||j.Kind==InboxNotifications.Kind?(Guid?)j.ReferenceId:j.Kind=="Email"||j.Kind=="Send"?(Guid?)a.DocumentId:i.DocumentId) equals (Guid?)d.Id into docs from d in docs.DefaultIfEmpty()
                  select new ProcessingJob(Guid.Empty,"","",0,default,null,"",null,""){Id=j.Id,Kind=j.Kind,State=j.State,Failures=j.Failures,AvailableUtc=j.AvailableUtc,StartedUtc=j.LeaseUtc,Error=j.Error,DocumentId=d==null?null:d.Id,DocumentNumber=d==null?"":d.Number!=""?d.Number:db.Artifacts.Where(a=>a.DocumentId==d.Id&&a.Kind=="Original").Select(a=>a.Name).FirstOrDefault()??""};
        if(!string.IsNullOrWhiteSpace(state))query=state=="Active"?query.Where(j=>j.State!="Done"&&j.State!="Cancelled"):state=="Retrying"?query.Where(j=>j.State=="Ready"&&j.Failures>0):query.Where(j=>j.State==state);
        if(documentId!=null)query=query.Where(j=>j.DocumentId==documentId);
        if(!string.IsNullOrWhiteSpace(search))query=query.Where(j=>j.DocumentNumber.Contains(search)||j.Kind.Contains(search)||j.Error.Contains(search));
        return query;
    }
    public static async Task<ProcessingJobPage> Jobs(Database db,DeliveryEnvironment env,string? state,string? search,Guid? documentId,int skip)
    {
        var query=JobQuery(db,env,state,search,documentId);var total=await query.CountAsync();skip=Math.Max(0,skip);var rows=await query.OrderByDescending(j=>j.StartedUtc??j.AvailableUtc).ThenBy(j=>j.Id).Skip(skip).Take(100).ToArrayAsync();return new(rows.Select(j=>j with{Error=OperationalLogs.Redact(j.Error)}).ToArray(),total,skip,100,skip+rows.Length<total);
    }
    public static async Task Failure(Database db,WorkItem job,Exception error,OperationalLogs logs)
    {
        db.ChangeTracker.Clear();job=await db.Jobs.SingleAsync(j=>j.Id==job.Id);job.Failures++;job.Error=OperationalLogs.Redact(error.GetType().Name+": "+error.Message);job.State=job.Failures>=8?"Failed":"Ready";job.AvailableUtc=DateTimeOffset.UtcNow.AddSeconds(Math.Min(3600,Math.Pow(2,job.Failures)*15));
        var document=job.Kind is "Validate" or InboxNotifications.Kind?await db.Documents.SingleOrDefaultAsync(d=>d.Id==job.ReferenceId):null;
        logs.Write("Error","Worker","JobFailed",job.Error,job.Environment,job.Id,document?.Id,document?.Number??"");
        if(document!=null&&job.Kind=="Validate"&&job.State=="Failed"){document.State=DocumentState.NeedsAttention;db.Audit(document,"worker","Validation processing failed",job.Error);}
        await db.SaveChangesAsync();
    }
}
