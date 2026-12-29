using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public sealed class Partners(Database db)
{
    public async Task<bool> PeppolOnly(StoredDocument d)=>d.RequiresPeppol||await db.PartnerPolicies.AsNoTracking().AnyAsync(x=>x.Environment==d.Environment&&x.Identifier==(d.Direction=="Outgoing"?d.Recipient:d.Sender)&&x.PeppolOnly);
    public async Task<string> InvoiceEmail(StoredDocument d) => d.Direction=="Outgoing"
        ? await db.PartnerPolicies.AsNoTracking().Where(p=>p.Environment==d.Environment&&p.Identifier==d.Recipient).Select(p=>p.InvoiceEmail).SingleOrDefaultAsync()??""
        : "";
    public async Task EnsureFallback(StoredDocument d,bool queued=false)
    {
        if(d.Direction!="Outgoing"||(!queued&&d.State!=DocumentState.RecipientMissing)||await PeppolOnly(d))throw new InvalidOperationException("Email fallback is blocked: Peppol-only policy or no confirmed missing recipient.");
    }
    public IQueryable<PartnerView> Query(DeliveryEnvironment env,string? role=null,string? status=null)
    {
        var docs=db.Documents.AsNoTracking().Where(d=>d.Environment==env&&d.State!=DocumentState.Deleted&&(d.Direction=="Outgoing"?d.Recipient:d.Sender)!="");
        var all=docs;
        if(role is "Customer" or "Both"){var keys=all.Where(d=>d.Direction=="Outgoing").Select(d=>d.Recipient);docs=docs.Where(d=>keys.Contains(d.Direction=="Outgoing"?d.Recipient:d.Sender));}
        if(role is "Supplier" or "Both"){var keys=all.Where(d=>d.Direction=="Incoming").Select(d=>d.Sender);docs=docs.Where(d=>keys.Contains(d.Direction=="Outgoing"?d.Recipient:d.Sender));}
        if(Enum.TryParse<DocumentState>(status,out var state)){var keys=all.Where(d=>d.State==state).Select(d=>d.Direction=="Outgoing"?d.Recipient:d.Sender);docs=docs.Where(d=>keys.Contains(d.Direction=="Outgoing"?d.Recipient:d.Sender));}
        var events=db.Events.Where(e=>e.Environment==env&&e.DocumentId!=null).GroupBy(e=>e.DocumentId).Select(g=>new{Id=g.Key,Latest=(DateTimeOffset?)g.Max(e=>e.TimestampUtc)});
        var source=from d in docs join e in events on (Guid?)d.Id equals e.Id into history from e in history.DefaultIfEmpty() select new{Key=d.Direction=="Outgoing"?d.Recipient:d.Sender,d.Direction,d.State,d.BusinessStatus,Latest=e.Latest??d.CreatedUtc};
        return source.GroupBy(d=>d.Key).Select(g=>new PartnerView("","",0,0,0,0,default,false,""){Identifier=g.Key,
            Name=docs.Where(d=>(d.Direction=="Outgoing"?d.Recipient:d.Sender)==g.Key&&d.Party!="").OrderByDescending(d=>d.CreatedUtc).ThenBy(d=>d.Id).Select(d=>d.Party).FirstOrDefault()??g.Key,
            Outgoing=g.Count(d=>d.Direction=="Outgoing"),Incoming=g.Count(d=>d.Direction=="Incoming"),Pending=g.Count(d=>d.Direction=="Outgoing"&&DocumentQueries.PendingStates.Contains(d.State)&&d.BusinessStatus!="BusinessRejected"),
            Attention=g.Count(d=>DocumentQueries.AttentionStates.Contains(d.State)||d.BusinessStatus=="BusinessRejected"),LastActivityUtc=g.Max(d=>d.Latest),PeppolOnly=db.PartnerPolicies.Any(p=>p.Environment==env&&p.Identifier==g.Key&&p.PeppolOnly),
            InvoiceEmail=db.PartnerPolicies.Where(p=>p.Environment==env&&p.Identifier==g.Key).Select(p=>p.InvoiceEmail).FirstOrDefault()??""});
    }
    public async Task<PartnerPage> Page(DeliveryEnvironment env,string? search,string? role,string? status,int skip)
    {
        var query=Query(env,role,status);
        if(!string.IsNullOrWhiteSpace(search))query=query.Where(p=>p.Name.Contains(search)||p.Identifier.Contains(search));
        var total=await query.CountAsync();skip=Math.Max(0,skip);var rows=await query.OrderBy(p=>p.Name).ThenBy(p=>p.Identifier).Skip(skip).Take(100).ToArrayAsync();return new(rows,total,skip,100,skip+rows.Length<total);
    }
    public Task Save(DeliveryEnvironment env,string identifier,bool peppolOnly,string actor,string? invoiceEmail=null)
        => SaveSettings(env,identifier,actor,peppolOnly,invoiceEmail);

    public Task SaveInvoiceEmail(DeliveryEnvironment env,string identifier,string invoiceEmail,string actor)
        => SaveSettings(env,identifier,actor,null,invoiceEmail);

    private async Task SaveSettings(DeliveryEnvironment env,string identifier,string actor,bool? peppolOnly,string? invoiceEmail)
    {
        if(string.IsNullOrWhiteSpace(identifier)||identifier.Length>256||!identifier.Contains(':'))throw new InvalidOperationException("Invalid partner identifier.");
        if(!await Query(env).AnyAsync(p=>p.Identifier==identifier))throw new InvalidOperationException("Partner not found in this environment.");
        var email=invoiceEmail?.Trim();
        if(invoiceEmail?.Any(char.IsControl)==true||email is {Length:>0}&&(email.Length>254||
           !System.Net.Mail.MailAddress.TryCreate(email,out var parsed)||parsed.Address!=email||!email.Contains('@')))
            throw new InvalidOperationException("InvalidPartnerInvoiceEmail");
        var policy=await db.PartnerPolicies.FindAsync(env,identifier);
        if(policy==null)
        {
            if(peppolOnly==null&&string.IsNullOrEmpty(email))return;
            policy=new PartnerPolicy{Environment=env,Identifier=identifier};
            db.PartnerPolicies.Add(policy);
        }
        if(peppolOnly is bool required)
        {
            policy.PeppolOnly=required;
            db.Audit(null,actor,"Partner delivery policy changed",$"{identifier}; PeppolOnly={required}",env);
        }
        if(email!=null&&email!=policy.InvoiceEmail)
        {
            db.Audit(null,actor,"Partner invoice email changed",System.Text.Json.JsonSerializer.Serialize(new{Identifier=identifier,Previous=policy.InvoiceEmail,Current=email}),env);
            policy.InvoiceEmail=email;
        }
        await db.SaveChangesAsync();
    }
}
