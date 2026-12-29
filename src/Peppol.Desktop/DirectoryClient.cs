using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Peppol.Desktop;

internal sealed record DirectoryQuery(string Name, string Identifier, string Country, bool Test, int Page = 0)
{
    public const int PageSize = 20;
    public string Host => Test ? "test-directory.peppol.eu" : "directory.peppol.eu";

    public Uri SearchUri()
    {
        if (Page is < 0 or >= 50 || (Name.Length == 0 && Identifier.Length == 0 && Country.Length == 0)
            || (Name.Length is > 0 and < 3) || Name.Length > 200 || Identifier.Length > 200
            || (Identifier.Length > 0 && !Identifier.Contains(':'))
            || (Country.Length > 0 && (Country.Length != 2 || !Country.All(char.IsAsciiLetter))))
            throw new ArgumentException(L.Text("DirectoryInvalid"));

        var parameters = new List<string>();
        void Add(string key, string value) => parameters.Add(key + "=" + Uri.EscapeDataString(value));
        if (Name.Length > 0) Add("name", Name);
        if (Identifier.Length > 0) Add("participant", Identifier.StartsWith("iso6523-actorid-upis::", StringComparison.Ordinal)
            ? Identifier : "iso6523-actorid-upis::" + Identifier);
        if (Country.Length > 0) Add("country", Country.ToUpperInvariant());
        Add("resultPageIndex", Page.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Add("resultPageCount", PageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return new Uri("https://" + Host + "/search/1.0/json?" + string.Join('&', parameters));
    }

    public Uri BrowserUri(string identifier) => new("https://" + Host
        + "/public/locale-en_US/menuitem-search?q=" + Uri.EscapeDataString(identifier));
}

internal sealed record DirectoryEntry(string Name, string Identifier, string Country, string Location, string Details,
    IReadOnlyList<string>? DocumentTypes=null,IReadOnlyList<string>? Websites=null,string AdditionalInfo="");
internal sealed record DirectoryResult(IReadOnlyList<DirectoryEntry> Entries, int Total, int Used, int Page);

internal sealed class DirectoryClient
{
    // Public directory requests carry no Windows or Digiteal credentials. Redirects are disabled.
    private static readonly HttpClient PublicHttp = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 4_000_000
    };
    private static readonly SemaphoreSlim RateLimit = new(1);
    private static DateTimeOffset nextRequest;
    private readonly HttpClient http;

    public DirectoryClient(HttpClient? client = null) => http = client ?? PublicHttp;

    public async Task<DirectoryResult> Search(DirectoryQuery query, CancellationToken cancellation)
    {
        var uri = query.SearchUri();
        await RateLimit.WaitAsync(cancellation);
        try
        {
            var delay = nextRequest - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellation);
            nextRequest = DateTimeOffset.UtcNow.AddMilliseconds(600);
        }
        finally { RateLimit.Release(); }

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await http.SendAsync(request, cancellation);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new HttpRequestException(L.Text("DirectoryRateLimited"));
        if (response.StatusCode != HttpStatusCode.OK)
            throw new HttpRequestException(string.Format(L.Text("DirectoryHttpError"), (int)response.StatusCode));
        var json = await response.Content.ReadAsStringAsync(cancellation);
        // The documented API can return an empty body for an empty result.
        if (string.IsNullOrWhiteSpace(json)) return new DirectoryResult([], 0, 0, query.Page);
        return Parse(json, query.Page);
    }

    internal static DirectoryResult Parse(string json, int page)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var total = root.GetProperty("total-result-count").GetInt32();
        var used = root.GetProperty("used-result-count").GetInt32();
        if (total < 0 || used is < 0 or > DirectoryQuery.PageSize || root.GetProperty("result-page-index").GetInt32() != page)
            throw new InvalidDataException(L.Text("DirectoryInvalidResponse"));
        var entries = new List<DirectoryEntry>();
        foreach (var match in root.GetProperty("matches").EnumerateArray())
        {
            var identifier = match.GetProperty("participantID").GetProperty("value").GetString() ?? "";
            var types = match.TryGetProperty("docTypes", out var documents)
                ? documents.EnumerateArray().Select(x => x.GetProperty("value").GetString()??"").Where(x=>x.Length>0).Distinct(StringComparer.Ordinal).ToArray() : [];
            foreach (var entity in match.GetProperty("entities").EnumerateArray())
            {
                var names = string.Join(" / ", entity.GetProperty("name").EnumerateArray().Select(x => x.GetProperty("name").GetString()));
                var country = entity.GetProperty("countryCode").GetString() ?? "";
                var location = entity.TryGetProperty("geoInfo", out var geo) ? geo.GetString() ?? "" : "";
                var details = names + "\n" + identifier + "\n" + country + "\n" + location;
                if (entity.TryGetProperty("website", out var websites))
                    details += "\n" + string.Join("\n", websites.EnumerateArray().Select(x => x.GetString()));
                if (entity.TryGetProperty("additionalInfo", out var additional)) details += "\n" + additional.GetString();
                var urls=entity.TryGetProperty("website",out var links)?links.EnumerateArray().Select(x=>x.GetString()??"").Where(x=>x.Length>0).ToArray():[];
                entries.Add(new DirectoryEntry(names, identifier, country, location, details + "\n\n" + L.Text("DirectoryDocumentTypes") + "\n" + string.Join("\n",types),types,urls,entity.TryGetProperty("additionalInfo",out var info)?info.GetString()??"":""));
            }
        }
        return new DirectoryResult(entries, total, used, page);
    }
}
