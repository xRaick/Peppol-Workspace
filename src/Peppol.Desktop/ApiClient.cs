using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Peppol.Contracts;
namespace Peppol.Desktop;
public sealed class ApiClient:IDisposable
{
    private readonly HttpClient client;
    internal XmlCorrectionReviewFlow XmlCorrections {get;}=new();
    internal ApiClient(HttpClient testClient){client=testClient;}
    public static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter()}};
    public ApiClient(string server) : this(LoginDestinationPolicy.ApprovedServer(server)) { }
    private ApiClient(Uri uri)
    {
        var credentials=new CredentialCache{{uri,"Negotiate",CredentialCache.DefaultNetworkCredentials},{uri,"NTLM",CredentialCache.DefaultNetworkCredentials}};
        client=new HttpClient(new HttpClientHandler{Credentials=credentials,AllowAutoRedirect=false}){BaseAddress=uri,Timeout=TimeSpan.FromMinutes(4)};client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
    }
    private async Task<HttpResponseMessage> Check(HttpResponseMessage response)
    {
        if(response.IsSuccessStatusCode)return response;
        var text=await response.Content.ReadAsStringAsync();var status=response.StatusCode;response.Dispose();
        if(status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)throw new InvalidOperationException(L.Text("AccessDenied"));
        if(status==HttpStatusCode.NotFound&&response.RequestMessage?.RequestUri?.AbsolutePath.EndsWith("/xml-corrections",StringComparison.Ordinal)==true)throw new ApiException(L.Text("XmlRepairServerUpdate"));
        if(status==HttpStatusCode.NotFound&&response.RequestMessage?.RequestUri?.AbsolutePath.EndsWith("/partners/invoice-email",StringComparison.Ordinal)==true)throw new ApiException(L.Text("PartnerInvoiceEmailServerUpdate"));
        if(status==HttpStatusCode.NotFound&&(response.RequestMessage?.RequestUri?.AbsolutePath.EndsWith("/dashboard",StringComparison.Ordinal)==true||response.RequestMessage?.RequestUri?.AbsolutePath.EndsWith("/documents/page",StringComparison.Ordinal)==true))throw new ApiException(L.Text("ServerUpdateNeeded"));
        try{using var json=JsonDocument.Parse(text);if(json.RootElement.TryGetProperty("message",out var message))throw new ApiException(L.Text(message.GetString()??"RequestFailed")+(json.RootElement.TryGetProperty("reference",out var reference)?" ("+reference.GetString()+")":""));}catch(JsonException){}
        throw new ApiException($"{L.Text("RequestFailed")} ({(int)status}).");
    }
    public async Task<T> Get<T>(string path){using var response=await Check(await client.GetAsync("api/"+path));return (await response.Content.ReadFromJsonAsync<T>(Json))!;}
    public async Task<T> Post<T>(string path,object value){using var response=await Check(await client.PostAsJsonAsync("api/"+path,value,Json));return (await response.Content.ReadFromJsonAsync<T>(Json))!;}
    public async Task<T> Put<T>(string path,object value){using var response=await Check(await client.PutAsJsonAsync("api/"+path,value,Json));return (await response.Content.ReadFromJsonAsync<T>(Json))!;}
    public async Task Save(SettingsUpdate update){using var response=await Check(await client.PutAsJsonAsync("api/admin/settings",update,Json));}
    public async Task<List<ImportResult>> Import(string[] paths,DeliveryEnvironment environment)
    {
        using var form=new MultipartFormDataContent();form.Add(new StringContent(environment.ToString()),"environment");foreach(var path in paths){var data=new ByteArrayContent(await System.IO.File.ReadAllBytesAsync(path));form.Add(data,"files",System.IO.Path.GetFileName(path));}
        using var response=await Check(await client.PostAsync("api/documents",form));return (await response.Content.ReadFromJsonAsync<List<ImportResult>>(Json))!;
    }
    public async Task AttachPdfs(Guid id,IReadOnlyList<string> paths,bool peppol,bool append=true)
    {
        using var form=new MultipartFormDataContent();
        long total=0;
        foreach(var path in paths)
        {
            var file=new System.IO.FileInfo(path);
            if(!file.Exists||!file.Extension.Equals(".pdf",StringComparison.OrdinalIgnoreCase)||file.Length>Peppol.Core.PeppolAttachments.MaximumPdfBytes)
                throw new ApiException(L.Text("PdfFileLimit"));
            total+=file.Length;
            if(total>59_000_000)throw new ApiException(L.Text("PdfUploadBatchLimit"));
            var stream=file.OpenRead();
            form.Add(new StreamContent(stream),"file",file.Name);
        }
        var route=$"api/documents/{id}/pdf?peppol={peppol.ToString().ToLowerInvariant()}&append={append.ToString().ToLowerInvariant()}";
        using var response=await Check(await client.PostAsync(route,form));
    }
    public async Task<byte[]> Download(string path){using var response=await Check(await client.GetAsync("api/"+path));return await response.Content.ReadAsByteArrayAsync();}
    public void Dispose()=>client.Dispose();
}
public sealed class ApiException(string message):Exception(message);
