using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Desktop;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class SecurityFixChecks
{
    private static void Assert(bool value){if(!value)throw new InvalidOperationException("Security regression check failed.");}
    private static async Task Reject<T>(Func<Task> action)where T:Exception{try{await action();}catch(T){return;}throw new Exception("Expected "+typeof(T).Name);}
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        await check("Windows login rejects unapproved origins and URI tricks before creating a credentialed client",()=>
        {
            foreach(var address in new[]{"https://unapproved-review-host.invalid","http://peppol.internal.example","https://peppol.internal.example.evil.invalid","https://user@peppol.internal.example","https://peppol.internal.example:8443","https://peppol.internal.example/path","https://peppol.internal.example/?q=1","https://peppol.internal.example/#fragment","https://peppol.internal.example.","https://192.0.2.15"})
            {var rejected=false;try{using var client=new ApiClient(address);}catch(InvalidOperationException){rejected=true;}Assert(rejected);}
            Assert(LoginDestinationPolicy.Validate("https://PEPPOL.INTERNAL.EXAMPLE:443/",["https://peppol.internal.example"]).AbsoluteUri=="https://peppol.internal.example/");return Task.CompletedTask;
        });
        await check("only explicitly approved machine-policy aliases extend login origins; credentials are scoped and redirects disabled",()=>
        {
            Assert(LoginDestinationPolicy.Validate("https://approved.company.example:8443",["https://approved.company.example:8443"]).Port==8443);
            var rejected=false;try{LoginDestinationPolicy.Validate("https://unapproved.invalid",["https://approved.company.example/path"]);}catch(InvalidOperationException){rejected=true;}Assert(rejected);
            const string origin = "https://peppol.internal.example";
            var denied = false;
            try { LoginDestinationPolicy.Validate(origin, []); } catch (InvalidOperationException) { denied = true; }
            Assert(denied);
            var uri = LoginDestinationPolicy.Validate(origin, [origin]);
            using var api = (ApiClient)Activator.CreateInstance(typeof(ApiClient), BindingFlags.NonPublic | BindingFlags.Instance, null, [uri], null)!;
            var http=(HttpClient)typeof(ApiClient).GetField("client",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(api)!;var handler=(HttpClientHandler)typeof(HttpMessageInvoker).GetField("_handler",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(http)!;
            Assert(!handler.UseDefaultCredentials&&!handler.AllowAutoRedirect);var cache=(CredentialCache)handler.Credentials!;Assert(cache.GetCredential(uri,"Negotiate")!=null&&cache.GetCredential(new Uri("https://unapproved.invalid"),"Negotiate")==null&&cache.GetCredential(uri,"Basic")==null);return Task.CompletedTask;
        });
        await DownloadChecks(root,check);
        await CorrelationChecks(root,check);
    }
    private static async Task DownloadChecks(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"security-downloads"),"","");using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();
        Configuration Config(int total,int idle)=>new(db,new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"Downloads:TotalTimeoutSeconds",total.ToString()},{"Downloads:IdleTimeoutSeconds",idle.ToString()},{"Setup:Test.Username","test"},{"Setup:Test.Password","test"}}).Build());
        var payload=JsonSerializer.SerializeToElement(new{documentUuid=Guid.NewGuid(),download=new{url="https://api-test.digiteal.eu/test.xml"}});
        await check("stalled download body times out even when its stream ignores cancellation",async()=>
        {
            var stream=new ReviewStream();var handler=new ReviewHandler((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(stream)}));var provider=new Digiteal(Config(5,1),handler);var clock=Stopwatch.StartNew();
            try{await Reject<TimeoutException>(()=>provider.Download(DeliveryEnvironment.Test,payload));Assert(clock.Elapsed<TimeSpan.FromSeconds(4)&&stream.TokenObserved);}finally{stream.Release.TrySetResult();}
        });
        await check("download total deadline is not extended by a slowly progressing body",async()=>
        {
            var stream=new ReviewStream(150);var provider=new Digiteal(Config(1,3),new ReviewHandler((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(stream)})));await Reject<TimeoutException>(()=>provider.Download(DeliveryEnvironment.Test,payload));Assert(stream.Reads>1);
        });
        await check("worker cancellation reaches body reads instead of becoming a provider timeout",async()=>
        {
            var stream=new ReviewStream();var provider=new Digiteal(Config(5,5),new ReviewHandler((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(stream)})));using var cancellation=new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            try{await Reject<OperationCanceledException>(()=>provider.Download(DeliveryEnvironment.Test,payload,cancellation.Token));Assert(stream.TokenObserved);}finally{stream.Release.TrySetResult();}
        });
        await check("expired-link renewal shares the total deadline and storage requests have no API credentials",async()=>
        {
            var calls=0;var storageAuthorized=false;var renewalAuthorized=false;
            var handler=new ReviewHandler(async(request,token)=>
            {
                calls++;if(calls==1){storageAuthorized|=request.Headers.Authorization!=null;await Task.Delay(250,token);return new(HttpStatusCode.Forbidden);}
                if(calls==2){renewalAuthorized=request.Headers.Authorization!=null;await Task.Delay(250,token);return new(HttpStatusCode.OK){Content=new StringContent("{\"download\":{\"url\":\"https://api-test.digiteal.eu/renewed.xml\"}}")};}
                storageAuthorized|=request.Headers.Authorization!=null;return new(HttpStatusCode.OK){Content=new StreamContent(new ReviewStream(150))};
            });
            var clock=Stopwatch.StartNew();await Reject<TimeoutException>(()=>new Digiteal(Config(1,3),handler).Download(DeliveryEnvironment.Test,payload));Assert(calls==3&&!storageAuthorized&&renewalAuthorized&&clock.Elapsed<TimeSpan.FromSeconds(3));
        });
        await check("download host and advertised size restrictions remain enforced",async()=>
        {
            var calls=0;var handler=new ReviewHandler((_,_)=>{calls++;var content=new ByteArrayContent([1]);content.Headers.ContentLength=52_428_801;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=content});});var provider=new Digiteal(Config(3,2),handler);
            await Reject<InvalidOperationException>(()=>provider.Download(DeliveryEnvironment.Test,JsonSerializer.SerializeToElement(new{url="https://api-test.digiteal.eu.evil.invalid/file"})));Assert(calls==0);await Reject<IOException>(()=>provider.Download(DeliveryEnvironment.Test,payload));Assert(calls==1);
        });
        await check("timed-out webhook retains raw evidence for bounded retry and later succeeds",async()=>
        {
            var stream=new ReviewStream();var sample=File.ReadAllBytes("samples/TEST-Invoice.xml");var success=false;
            using var isolated=new TestFactory(Path.Combine(root,"security-retry"),"","");using var retries=isolated.WithWebHostBuilder(builder=>
            {
                builder.ConfigureAppConfiguration((_,config)=>config.AddInMemoryCollection(new Dictionary<string,string?>{{"Downloads:TotalTimeoutSeconds","3"},{"Downloads:IdleTimeoutSeconds","1"}}));
                builder.ConfigureServices(services=>{services.RemoveAll<HttpMessageHandler>();services.AddSingleton<HttpMessageHandler>(new ReviewHandler((_,_)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=success?new ByteArrayContent(sample):new StreamContent(stream)})));});
            });
            using var http=retries.CreateClient(new(){BaseAddress=new Uri("https://localhost")});http.DefaultRequestHeaders.Add("Authorization","Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("provider:a-long-test-webhook-password")));await http.PostAsJsonAsync("/webhooks/test",new{changeType="PEPPOL_DOCUMENT_RECEIVED",download=new{url="https://api-test.digiteal.eu/doc.xml",checksum=new{sha256=Convert.ToBase64String(SHA256.HashData(sample))}}});
            using var unit=retries.Services.CreateScope();var database=unit.ServiceProvider.GetRequiredService<Database>();var job=await database.Jobs.SingleAsync();
            try{await unit.ServiceProvider.GetRequiredService<Processing>().Run(job);throw new Exception("Expected stalled download.");}catch(TimeoutException ex){await ProcessingDiagnostics.Failure(database,job,ex,unit.ServiceProvider.GetRequiredService<OperationalLogs>());}finally{stream.Release.TrySetResult();}
            var retained=await database.Inbox.SingleAsync();Assert(retained.DocumentId==null&&File.Exists(unit.ServiceProvider.GetRequiredService<Archive>().Resolve(retained.RawKey))&&await database.Documents.CountAsync()==0);job=await database.Jobs.SingleAsync();Assert(job.State=="Ready"&&job.Failures==1);
            stream=new ReviewStream();using(var shutdown=new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))try{await Reject<OperationCanceledException>(()=>unit.ServiceProvider.GetRequiredService<Processing>().Run(job,shutdown.Token));Assert(job.Failures==1&&stream.TokenObserved);}finally{stream.Release.TrySetResult();}
            success=true;await unit.ServiceProvider.GetRequiredService<Processing>().Run(job);Assert(job.State=="Done"&&await database.Documents.CountAsync(d=>d.Direction=="Incoming")==1);
        });
    }
    private static async Task CorrelationChecks(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"security-correlation"),"","");using var http=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});http.DefaultRequestHeaders.Add("Authorization","Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("provider:a-long-test-webhook-password")));
        async Task<SendAttempt> Seed(DeliveryEnvironment env=DeliveryEnvironment.Test,bool unknown=false)
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var doc=new StoredDocument{Environment=env,Number=Guid.NewGuid().ToString(),OriginalHash=Guid.NewGuid().ToString(),State=DocumentState.Submitted};db.Documents.Add(doc);var attempt=new SendAttempt{Environment=env,DocumentId=doc.Id,OperationId=unknown?"":Guid.NewGuid().ToString(),ProviderDocumentId=unknown?"":Guid.NewGuid().ToString(),Status="Submitted"};db.Attempts.Add(attempt);await db.SaveChangesAsync();return attempt;
        }
        async Task<Guid> Queue(object data){var result=await http.PostAsJsonAsync("/webhooks/test",data);Assert(result.IsSuccessStatusCode);using var scope=factory.Services.CreateScope();return (await scope.ServiceProvider.GetRequiredService<Database>().Inbox.OrderByDescending(x=>x.ReceivedUtc).FirstAsync()).Id;}
        var a=await Seed();var b=await Seed();var live=await Seed(DeliveryEnvironment.Live);
        foreach(var (name,operation,integrator,provider,xml) in new[]{
            ("operation versus internal ID",a.OperationId,b.Id.ToString(),"",""),
            ("operation versus provider ID",a.OperationId,"",b.ProviderDocumentId,""),
            ("unresolved internal ID",a.OperationId,Guid.NewGuid().ToString(),"",""),
            ("wrong known operation",Guid.NewGuid().ToString(),a.Id.ToString(),"",""),
            ("cross-environment internal ID",a.OperationId,live.Id.ToString(),"",""),
            ("legacy XML versus explicit ID",a.OperationId,"","",$"<Receipt><ID>{b.Id}</ID></Receipt>"),
            ("multiple legacy XML IDs","","","",$"<Receipt><ID>{a.Id}</ID><ID>{b.Id}</ID></Receipt>")})
        {
            await check("conflicting callback is quarantined without status changes: "+name,async()=>
            {
                var id=await Queue(new{changeType="PEPPOL_SEND_PROCESSING_OUTCOME",operationId=operation,integratorDocumentId=integrator,peppolInstanceIdentifier=provider,peppolFileContent=xml.Length==0?"":Convert.ToBase64String(Encoding.UTF8.GetBytes(xml)),status="OK",executionTimestamp=Guid.NewGuid()});
                using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();var job=await db.Jobs.SingleAsync(j=>j.ReferenceId==id);
                try{await scope.ServiceProvider.GetRequiredService<Processing>().Run(job);throw new Exception("Conflicting callback applied.");}catch(InvalidDataException ex){await ProcessingDiagnostics.Failure(db,job,ex,scope.ServiceProvider.GetRequiredService<OperationalLogs>());}
                Assert((await db.Documents.FindAsync(a.DocumentId))!.State==DocumentState.Submitted&&(await db.Documents.FindAsync(b.DocumentId))!.State==DocumentState.Submitted&&(await db.Inbox.FindAsync(id))!.DocumentId==null);Assert(!await db.Events.AnyAsync(e=>e.Action=="Delivery confirmed"));
            });
        }
        await check("consistent callback accepts canonical internal GUID and learns previously unknown provider identifiers",async()=>
        {
            var fresh=await Seed(unknown:true);var operation=Guid.NewGuid().ToString();var provider=Guid.NewGuid().ToString();var id=await Queue(new{changeType="PEPPOL_SEND_PROCESSING_OUTCOME",operationId=operation,integratorDocumentId=fresh.Id.ToString().ToUpperInvariant(),peppolInstanceIdentifier=provider,status="OK"});using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(j=>j.ReferenceId==id));var attempt=(await db.Attempts.FindAsync(fresh.Id))!;Assert(attempt.OperationId==operation&&attempt.ProviderDocumentId==provider&&(await db.Documents.FindAsync(fresh.DocumentId))!.State==DocumentState.Delivered);
        });
        await check("ambiguous stored provider identifiers never choose the first attempt",async()=>
        {
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();(await db.Attempts.FindAsync(b.Id))!.ProviderDocumentId=a.ProviderDocumentId;await db.SaveChangesAsync();await Reject<InvalidDataException>(()=>CallbackCorrelation.Resolve(db,DeliveryEnvironment.Test,"","",a.ProviderDocumentId));
        });
    }
}
internal sealed class ReviewHandler(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> respond):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>respond(request,token);
}
internal sealed class ReviewStream(int delay=0):Stream
{
    public TaskCompletionSource Release{get;}=new();public int Reads;public bool TokenObserved;
    public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;public override long Length=>0;public override long Position{get=>0;set=>throw new NotSupportedException();}
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default){TokenObserved|=token.CanBeCanceled;Reads++;if(delay==0){await Release.Task;return 0;}await Task.Delay(delay,token);buffer.Span[0]=1;return 1;}
    public override Task<int> ReadAsync(byte[] buffer,int offset,int count,CancellationToken token)=>ReadAsync(buffer.AsMemory(offset,count),token).AsTask();
    public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();public override void Flush(){}public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();public override void SetLength(long value)=>throw new NotSupportedException();public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
