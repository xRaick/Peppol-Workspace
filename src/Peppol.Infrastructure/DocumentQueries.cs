using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public static class DocumentQueries
{
    public static readonly DocumentState[] AttentionStates=[DocumentState.Invalid,DocumentState.RecipientMissing,DocumentState.UnsupportedRecipient,DocumentState.Rejected,DocumentState.OutcomeUnknown,DocumentState.NeedsAttention];
    public static readonly DocumentState[] PendingStates=[DocumentState.Imported,DocumentState.Ready,DocumentState.Queued,DocumentState.Submitting,DocumentState.Submitted,DocumentState.EmailQueued];
    public static IQueryable<StoredDocument> Filter(Database db,DeliveryEnvironment env,string? search,string? direction,string? status,string? channel,DateTimeOffset? from,DateTimeOffset? until,string? category=null,decimal? exactAmount=null)
    {
        var query=db.Documents.AsNoTracking().Where(x=>x.Environment==env&&x.State!=DocumentState.Deleted);
        if(!string.IsNullOrWhiteSpace(search)){var numeric=exactAmount!=null||decimal.TryParse(search,System.Globalization.NumberStyles.AllowDecimalPoint|System.Globalization.NumberStyles.AllowLeadingSign,System.Globalization.CultureInfo.InvariantCulture,out _);var amount=exactAmount??(numeric?decimal.Parse(search,System.Globalization.CultureInfo.InvariantCulture):0);query=query.Where(x=>x.Number.Contains(search)||x.Party.Contains(search)||x.Sender.Contains(search)||x.Recipient.Contains(search)||x.Currency.Contains(search)||(numeric&&x.Amount==amount));}
        if(from!=null)query=query.Where(x=>x.CreatedUtc>=from);if(until!=null)query=query.Where(x=>x.CreatedUtc<until);
        if(channel is "Peppol" or "Email")query=query.Where(x=>db.Attempts.Any(a=>a.DocumentId==x.Id&&a.Channel==channel)||(channel=="Peppol"&&x.Direction=="Incoming"));
        if(direction is "Outgoing" or "Incoming")query=query.Where(x=>x.Direction==direction);
        if(status is "InboxProcessed" or "InboxUnprocessed")
        {
            var processed=status=="InboxProcessed";
            query=query.Where(x=>x.Direction=="Incoming"&&x.Kind=="Invoice"&&x.State==DocumentState.Received&&x.InboxProcessed==processed);
        }
        else if(Enum.TryParse<DocumentState>(status,out var state))query=query.Where(x=>x.State==state);
        if(category=="attention")query=query.Where(x=>AttentionStates.Contains(x.State)||x.BusinessStatus=="BusinessRejected");
        if(category=="pending")query=query.Where(x=>x.Direction=="Outgoing"&&PendingStates.Contains(x.State)&&x.BusinessStatus!="BusinessRejected");
        if(category=="received-recent"){var since=DateTimeOffset.UtcNow.AddDays(-30);query=query.Where(x=>x.Direction=="Incoming"&&x.CreatedUtc>=since);}
        if(category=="delivered-recent"){var since=DateTimeOffset.UtcNow.AddDays(-30);var confirmed=DeliveryIds(db,env,since);query=query.Where(x=>x.Direction=="Outgoing"&&x.State==DocumentState.Delivered&&confirmed.Contains(x.Id));}
        return query;
    }
    private static IQueryable<Guid> DeliveryIds(Database db,DeliveryEnvironment env,DateTimeOffset since)=>db.Events.Where(x=>x.Environment==env&&x.DocumentId!=null&&x.TimestampUtc>=since&&(x.Action=="Delivery confirmed"||(x.Action=="Delivery notification"&&(x.Details.Contains("\"status\":\"OK\"")||x.Details.Contains("\"status\": \"OK\""))))).Select(x=>x.DocumentId!.Value).Distinct();
    public static async Task<DashboardView> Dashboard(Database db,DeliveryEnvironment env,DateTimeOffset now)
    {
        var since=now.AddDays(-30);var docs=db.Documents.AsNoTracking().Where(x=>x.Environment==env&&x.State!=DocumentState.Deleted);
        var pending=await docs.CountAsync(x=>x.Direction=="Outgoing"&&PendingStates.Contains(x.State)&&x.BusinessStatus!="BusinessRejected");
        var received=await docs.CountAsync(x=>x.Direction=="Incoming"&&x.CreatedUtc>=since);
        var deliveredIds=DeliveryIds(db,env,since);var delivered=await docs.CountAsync(x=>x.Direction=="Outgoing"&&x.State==DocumentState.Delivered&&deliveredIds.Contains(x.Id));
        var attention=await docs.CountAsync(x=>AttentionStates.Contains(x.State)||x.BusinessStatus=="BusinessRejected");
        var activity=await (from e in db.Events.AsNoTracking() join d in docs on e.DocumentId equals (Guid?)d.Id where e.Environment==env&&!e.Action.StartsWith("Inbox notification") orderby e.Id descending select new DashboardActivity(d.Id,d.Number,d.Party,e.Action,e.TimestampUtc)).Take(10).ToListAsync();
        return new(pending,received,delivered,attention,since,activity);
    }
}
