using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Peppol.Core;
using Peppol.Contracts;
namespace Peppol.Infrastructure;

public sealed class Digiteal(Configuration config,HttpMessageHandler handler)
{
    public static readonly TimeSpan Timeout=TimeSpan.FromMinutes(3);
    private async Task<HttpClient> Client(DeliveryEnvironment env)
    {
        await config.EnsureEnvironment(env);
        var user=await config.Get($"{env}.Username");var password=await config.Get($"{env}.Password");
        if(string.IsNullOrWhiteSpace(user)||string.IsNullOrWhiteSpace(password))throw new InvalidOperationException(env==DeliveryEnvironment.Test?"DigitealTestCredentialsMissing":"Configure Live API credentials.");
        var client=new HttpClient(handler,false){BaseAddress=Safety.Api(env,config.LiveUnlocked),Timeout=Timeout};
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}")));return client;
    }
    public async Task<(int Code,string Body)> Request(DeliveryEnvironment env,HttpMethod method,string relative,HttpContent? content=null,CancellationToken cancellationToken=default)
    {
        using var client=await Client(env);var target=new Uri(client.BaseAddress!,relative);Safety.CheckDestination(target,env,config.LiveUnlocked);
        using var request=new HttpRequestMessage(method,target){Content=content};using var response=await client.SendAsync(request,cancellationToken);var body=await response.Content.ReadAsStringAsync(cancellationToken);
        if((int)response.StatusCode is >=300 and <400)throw new InvalidOperationException("Digiteal redirect refused. No credentials or document were forwarded.");
        return ((int)response.StatusCode,body);
    }
    private static string SupportedTypesPath(string recipient)=>$"peppol/remote-participants/{Uri.EscapeDataString(recipient)}/generic/supported-document-types";
    public async Task<DigitealTestResult> CheckTestAccess(CancellationToken cancellationToken=default)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var (code,_)=await Request(DeliveryEnvironment.Test,HttpMethod.Get,"peppol/registered-participants",cancellationToken:timeout.Token);
            var outcome=code switch{200=>"DigitealTestAccepted",401=>"DigitealTestUnauthorized",403=>"DigitealTestForbidden",429=>"DigitealTestRateLimited",>=500=>"DigitealTestUnavailable",_=>"DigitealTestInconclusive"};
            return new(outcome,code);
        }
        catch(InvalidOperationException ex)when(ex.Message=="DigitealTestCredentialsMissing"){return new("DigitealTestCredentialsMissing",null);}
        catch(System.Security.Cryptography.CryptographicException){return new("DigitealTestSecretUnreadable",null);}
        catch(FormatException){return new("DigitealTestSecretUnreadable",null);}
        catch(InvalidOperationException ex)when(ex.Message.StartsWith("Digiteal redirect refused.",StringComparison.Ordinal)){return new("DigitealTestRedirect",null);}
        catch(HttpRequestException){return new("DigitealTestUnavailable",null);}
        catch(OperationCanceledException)when(!cancellationToken.IsCancellationRequested){return new("DigitealTestTimeout",null);}
    }
    public async Task<(string Outcome,int Code,string Body)> Lookup(StoredDocument d)
    {
        var recipient=d.Environment==DeliveryEnvironment.Test?config.TestIdentifier:d.Recipient;
        var response=await Request(d.Environment,HttpMethod.Get,SupportedTypesPath(recipient));
        var outcome=Safety.LookupOutcome(response.Code,response.Body);
        if(outcome=="Found")
        {
            using var json=JsonDocument.Parse(response.Body);
            var entries=json.RootElement.ValueKind==JsonValueKind.Array?json.RootElement.EnumerateArray().ToArray():[json.RootElement];
            var supports=entries.Any(p=>p.TryGetProperty("documentTypes",out var list)&&list.ValueKind==JsonValueKind.Array&&list.EnumerateArray().Any(t=>Text(t,"documentTypeIdentifier")=="busdox-docid-qns::"+d.DocumentType&&Text(t,"processIdentifier")=="cenbii-procid-ubl::"+d.Process));
            outcome=supports?"Supported":"Unsupported";
        }
        return(outcome,response.Code,response.Body);
    }
    public async Task<(int Code,string Body)> Send(SendAttempt attempt,byte[] bytes)
    {
        using var form=new MultipartFormDataContent();var file=new ByteArrayContent(bytes);file.Headers.ContentType=new MediaTypeHeaderValue("application/xml");form.Add(file,"document","document.xml");
        return await Request(attempt.Environment,HttpMethod.Post,$"peppol/outbound-ubl-documents-async?id={attempt.Id:D}&retryStrategy=NO_RETRIES",form);
    }
    public async Task<byte[]> Download(DeliveryEnvironment env,JsonElement payload,CancellationToken cancellationToken=default)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);deadline.CancelAfter(config.DownloadTotalTimeout);
        try
        {
        var download=payload.TryGetProperty("download",out var item)?item:payload;
        var link=Text(download,"url");
        if(link.Length==0)throw new InvalidDataException("Document download link is missing.");
        var bytes=await DownloadLink(env,link,deadline.Token);
        if(bytes!=null)return bytes;
        var id=Text(payload,"documentUuid");if(id.Length==0)id=Text(payload,"documentId");
        if(!Guid.TryParse(id,out _))throw new InvalidDataException("Expired link cannot be renewed: document UUID is missing.");
        var renewed=await Request(env,HttpMethod.Get,"peppol/inbound-documents/"+id,cancellationToken:deadline.Token);
        if(renewed.Code!=200)throw new IOException("Cannot renew document link.");
        using var json=JsonDocument.Parse(renewed.Body);var root=json.RootElement;var fresh=root.TryGetProperty("download",out var nested)?nested:root;
        return await DownloadLink(env,Text(fresh,"url"),deadline.Token)??throw new IOException("Renewed link has expired.");
        }
        catch(OperationCanceledException)when(!cancellationToken.IsCancellationRequested){throw new TimeoutException("Document download exceeded its total or idle deadline. Notification retained for retry.");}
    }
    private async Task<byte[]?> DownloadLink(DeliveryEnvironment env,string link,CancellationToken cancellationToken)
    {
        var uri=new Uri(link);var allowed=(await config.Get($"{env}.DownloadHosts",Safety.Api(env,config.LiveUnlocked).Host)).Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        if(uri.Scheme!="https"||uri.Port!=443||uri.UserInfo.Length!=0||!allowed.Contains(uri.Host,StringComparer.OrdinalIgnoreCase)||IPAddress.TryParse(uri.Host,out _))throw new InvalidOperationException("Document download host is not approved. Ask the administrator to configure the exact provider storage hostname on the server.");
        // No API authorization header is sent to temporary storage URLs. Redirects are never followed.
        using var idle=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);idle.CancelAfter(config.DownloadIdleTimeout);
        using var client=new HttpClient(handler,false){Timeout=System.Threading.Timeout.InfiniteTimeSpan};using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,idle.Token);
        if(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Gone)return null;
        response.EnsureSuccessStatusCode();if((int)response.StatusCode!=200)throw new IOException("Download redirects are not allowed.");
        if(response.Content.Headers.ContentLength>52_428_800)throw new IOException("Incoming document exceeds the 50 MB limit.");
        await using var stream=await response.Content.ReadAsStreamAsync(idle.Token);using var output=new MemoryStream();var buffer=new byte[81920];
        while(true)
        {
            idle.CancelAfter(config.DownloadIdleTimeout);
            var count=await stream.ReadAsync(buffer.AsMemory(),idle.Token).AsTask().WaitAsync(idle.Token);
            if(count==0)break;
            if(output.Length+count>52_428_800)throw new IOException("Incoming document exceeds the 50 MB limit.");
            await output.WriteAsync(buffer.AsMemory(0,count),idle.Token);
        }
        return output.ToArray();
    }
    public static string Text(JsonElement item,string key)=>item.ValueKind==JsonValueKind.Object&&item.TryGetProperty(key,out var value)?value.ToString():"";
}
