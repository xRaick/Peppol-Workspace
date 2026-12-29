using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public static class CallbackCorrelation
{
    public static async Task<SendAttempt?> Resolve(Database db,DeliveryEnvironment environment,string operation,string integrator,string provider,IEnumerable<string>? xmlReferences=null)
    {
        if(operation.Length>200||provider.Length>200||integrator.Length>100)throw Rejected();
        Guid internalId=default;
        if(integrator.Length>0&&!Guid.TryParse(integrator,out internalId))throw Rejected();
        var references=(xmlReferences??[]).Where(x=>x.Length>0).Distinct(StringComparer.Ordinal).Take(1001).ToArray();
        if(references.Length>1000)throw Rejected();
        var internalReferences=references.Select(x=>Guid.TryParse(x,out var id)?id:Guid.Empty).Where(x=>x!=Guid.Empty).ToArray();
        var candidates=await db.Attempts.Where(x=>x.Environment==environment&&x.Channel=="Peppol"&&
            ((operation!=""&&x.OperationId==operation)||(integrator!=""&&x.Id==internalId)||(provider!=""&&x.ProviderDocumentId==provider)||internalReferences.Contains(x.Id)||(x.ProviderDocumentId!=""&&references.Contains(x.ProviderDocumentId)))).Take(2).ToListAsync();
        if(candidates.Count>1)throw Rejected();
        if(candidates.Count==0)return null;
        Validate(candidates[0],operation,integrator,provider);return candidates[0];
    }
    public static void Validate(SendAttempt attempt,string operation,string integrator,string provider)
    {
        if(integrator.Length>0&&(!Guid.TryParse(integrator,out var id)||id!=attempt.Id))throw Rejected();
        if(operation.Length>0&&attempt.OperationId.Length>0&&!Same(operation,attempt.OperationId))throw Rejected();
        if(provider.Length>0&&attempt.ProviderDocumentId.Length>0&&!Same(provider,attempt.ProviderDocumentId))throw Rejected();
        // Previously unknown provider/operation IDs may be learned only after a unique internal or stored ID resolves the attempt.
    }
    private static bool Same(string a,string b)=>Guid.TryParse(a,out var first)&&Guid.TryParse(b,out var second)?first==second:string.Equals(a,b,StringComparison.Ordinal);
    private static InvalidDataException Rejected()=>new("Conflicting or ambiguous callback correlation identifiers. Notification retained for reconciliation; no delivery status was changed.");
}
