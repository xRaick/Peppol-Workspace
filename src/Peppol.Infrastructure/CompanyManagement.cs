using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;

namespace Peppol.Infrastructure;

public sealed class CompanyManagement(Database db, Configuration config, Digiteal provider, OperationalLogs logs)
{
    public const string Register = "RegisterCompany";
    public const string Update = "UpdateCompany";
    private const string Requested = "Company setup requested";
    private const string Submitted = "Company setup submission started";
    private const string Result = "Company setup result";
    private sealed record SavedRequest(string Kind, CompanyProfile Profile, string Actor);
    public static bool IsJob(string kind) => kind is Register or Update;
    private static string Prefix(Guid id) => id.ToString("D") + "|";
    private static string Hash(CompanyProfile profile) => Archive.Hash(JsonSerializer.SerializeToUtf8Bytes(profile));

    public async Task<CompanyProfile> Profile()
    {
        async Task<string> Get(string key, string fallback = "") => (await config.Get("Company." + key, fallback)).Trim();
        return new(await Get("Identifier"), await Get("Name"), (await Get("CountryCode")).ToUpperInvariant(),
            await Get("ContactFirstName"), await Get("ContactLastName"), await Get("ContactEmail"), await Get("ContactPhone"),
            (await Get("ContactLanguage", "EN")).ToUpperInvariant(), await Get("Website"), await Get("AdditionalInfo"));
    }

    private async Task Guard(DeliveryEnvironment environment, CompanyProfile profile)
    {
        await config.EnsureEnvironment(environment);
        if (!Regex.IsMatch(profile.Identifier, @"^[0-9]{4}:[a-zA-Z0-9._~-]{1,130}$"))
            throw new InvalidOperationException("CompanyIdentifierInvalid");
        if (environment == DeliveryEnvironment.Test && profile.Identifier != config.TestIdentifier)
            throw new InvalidOperationException("CompanyTestIdentifierRequired");
    }

    private static void Validate(CompanyProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Name) || profile.Name.Length > 250 || profile.CountryCode.Length != 2
            || !profile.CountryCode.All(char.IsAsciiLetter) || string.IsNullOrWhiteSpace(profile.FirstName)
            || string.IsNullOrWhiteSpace(profile.LastName) || string.IsNullOrWhiteSpace(profile.Phone)
            || profile.Language is not ("EN" or "FR" or "NL") || !MailAddress.TryCreate(profile.Email, out var mail)
            || mail.Address != profile.Email || profile.Email.Contains('\r') || profile.Email.Contains('\n')
            || profile.FirstName.Length > 100 || profile.LastName.Length > 100 || profile.Phone.Length > 60
            || profile.Website.Length > 1000 || profile.AdditionalInfo.Length > 2000)
            throw new InvalidOperationException("CompanyProfileIncomplete");
        if (profile.Website.Length > 0 && (!Uri.TryCreate(profile.Website, UriKind.Absolute, out var website)
            || website.Scheme is not ("https" or "http") || website.UserInfo.Length > 0))
            throw new InvalidOperationException("CompanyWebsiteInvalid");
    }

    public async Task<CompanyRegistration> Check(string actor)
    {
        var environment = await config.Current();
        var profile = await Profile();
        await Guard(environment, profile);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        (int Code,string Body) result;
        try { result = await provider.Request(environment, HttpMethod.Get, ParticipantPath(profile.Identifier), cancellationToken: timeout.Token); }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            db.Audit(null, actor, "Company registration checked", profile.Identifier + "; " + ex.GetType().Name, environment);
            await db.SaveChangesAsync();
            return new(environment, profile.Identifier, "CompanyCheckFailed", 0, "", "", DateTimeOffset.UtcNow, Hash(profile));
        }
        var state = result.Code switch { 200 => "CompanyRegistered", 404 => "CompanyNotRegistered", 401 or 403 => "CompanyAccessDenied", _ => "CompanyCheckFailed" };
        var name = "";
        var details = "";
        if (result.Code == 200)
        {
            using var json = JsonDocument.Parse(result.Body);
            var root = json.RootElement;
            var identifier = Digiteal.Text(root, "peppolIdentifier");
            if (identifier != profile.Identifier) throw new InvalidDataException("CompanyCheckFailed");
            name = Digiteal.Text(root, "name");
            // Return only participant metadata, never a complete provider configuration or a secret.
            var properties = new[] { "peppolIdentifier", "name", "countryCode", "registrationDate", "limitedToOutboundTraffic", "supportedDocumentTypes" };
            details = string.Join("\n", properties.Select(key => Digiteal.Text(root, key)).Where(value => value.Length > 0));
        }
        db.Audit(null, actor, "Company registration checked", profile.Identifier + "; HTTP " + result.Code, environment);
        await db.SaveChangesAsync();
        return new(environment, profile.Identifier, state, result.Code, name, details, DateTimeOffset.UtcNow, Hash(profile));
    }

    public async Task<CompanySetupOperation> Start(string kind, CompanySetupRequest request, string actor)
    {
        if (!IsJob(kind) || request.RequestId == Guid.Empty || !request.Confirmed) throw new InvalidOperationException("CompanyConfirmationRequired");
        var environment = await config.Current();
        if (request.Environment != environment) throw new InvalidOperationException("EnvironmentChanged");
        var existing = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.RequestId);
        if (existing != null)
        {
            if (existing.Environment != environment || existing.Kind != kind) throw new InvalidOperationException("CompanyRequestConflict");
            var saved = await ReadRequest(existing.Id);
            if (Hash(saved.Profile) != request.ProfileHash) throw new InvalidOperationException("CompanyRequestConflict");
            return await Operation(existing);
        }
        var profile = await Profile();
        await Guard(environment, profile);
        Validate(profile);
        if (Hash(profile) != request.ProfileHash) throw new InvalidOperationException("CompanySettingsChanged");
        var job = new WorkItem { Id = request.RequestId, ReferenceId = request.RequestId, Kind = kind, Environment = environment };
        db.Jobs.Add(job);
        db.Audit(null, actor, Requested, Prefix(job.Id) + JsonSerializer.Serialize(new SavedRequest(kind, profile, actor)), environment);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (!await db.Jobs.AnyAsync(x => x.Id == request.RequestId)) throw;
            return await Start(kind, request, actor);
        }
        return await Operation(job);
    }

    public async Task<CompanySetupOperation> Status(Guid id)
    {
        var environment = await config.Current();
        var job = await db.Jobs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Environment == environment && (x.Kind == Register || x.Kind == Update))
            ?? throw new KeyNotFoundException("CompanyOperationMissing");
        return await Operation(job);
    }

    private async Task<SavedRequest> ReadRequest(Guid id)
    {
        var prefix = Prefix(id);
        var audit = await db.Events.SingleAsync(x => x.Action == Requested && x.Details.StartsWith(prefix));
        return JsonSerializer.Deserialize<SavedRequest>(audit.Details[prefix.Length..])!;
    }

    private async Task<CompanySetupOperation> Operation(WorkItem job)
    {
        var prefix = Prefix(job.Id);
        var result = await db.Events.Where(x => x.Action == Result && x.Details.StartsWith(prefix)).OrderByDescending(x => x.Id).FirstOrDefaultAsync();
        if (result != null) return JsonSerializer.Deserialize<CompanySetupOperation>(result.Details[prefix.Length..])!;
        var submitted = await db.Events.AnyAsync(x => x.Action == Submitted && x.Details.StartsWith(prefix));
        return new(job.Id, job.Environment, job.Kind, job.State == "Failed" ? "Failed" : submitted ? "Submitting" : job.State == "Running" ? "Checking" : "Queued",
            job.State == "Failed" ? "CompanyJobFailed" : "CompanySetupPending", null, job.Error, await RequestedTime(db,job));
    }

    private async Task Finish(WorkItem job, string state, string message, int? code = null, string details = "")
    {
        var result = new CompanySetupOperation(job.Id, job.Environment, job.Kind, state, message, code, details, await RequestedTime(db,job));
        db.Audit(null, "worker", Result, Prefix(job.Id) + JsonSerializer.Serialize(result), job.Environment);
        job.State = "Done";
        await db.SaveChangesAsync();
        logs.Write(state=="Succeeded"?"Information":"Warning","Worker","CompanySetupResult",message+(code==null?"":"; HTTP "+code),job.Environment,job.Id);
    }

    public async Task Run(WorkItem job)
    {
        var prefix = Prefix(job.Id);
        if (await db.Events.AnyAsync(x => x.Action == Result && x.Details.StartsWith(prefix))) return;
        if (await db.Events.AnyAsync(x => x.Action == Submitted && x.Details.StartsWith(prefix)))
        {
            await Finish(job, "OutcomeUnknown", "CompanyOutcomeUnknown");
            return;
        }
        var request = await ReadRequest(job.Id);
        await Guard(job.Environment, request.Profile);
        Validate(request.Profile);
        var submitting = false;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var status = await provider.Request(job.Environment, HttpMethod.Get, ParticipantPath(request.Profile.Identifier), cancellationToken: timeout.Token);
            if(status.Code==200)
            {
                using var participant=JsonDocument.Parse(status.Body);
                if(Digiteal.Text(participant.RootElement,"peppolIdentifier")!=request.Profile.Identifier)
                {
                    await Finish(job,"Failed","CompanyCheckFailed",200);
                    return;
                }
            }
            if (job.Kind == Register && status.Code == 200)
            {
                await Finish(job, "Succeeded", "CompanyAlreadyRegistered", 200);
                return;
            }
            if ((job.Kind == Register && status.Code != 404) || (job.Kind == Update && status.Code != 200))
            {
                await Finish(job, "Failed", status.Code == 404 ? "CompanyNotRegistered" : "CompanyCheckFailed", status.Code);
                return;
            }
            // The immutable request snapshot and submission boundary survive a service restart.
            db.Audit(null, request.Actor, Submitted, prefix + request.Profile.Identifier, job.Environment);
            await db.SaveChangesAsync();
            submitting = true;
            var profile = request.Profile;
            var company = new { name = profile.Name, countryCode = profile.CountryCode, contactPerson = new { firstName = profile.FirstName, lastName = profile.LastName, email = profile.Email, phoneNumber = profile.Phone, language = profile.Language }, website = profile.Website.Length == 0 ? null : profile.Website, additionalInfo = profile.AdditionalInfo };
            var body = job.Kind == Register
                ? JsonSerializer.Serialize(new { peppolIdentifier = profile.Identifier, company.name, company.countryCode, company.contactPerson, company.website, company.additionalInfo, limitedToOutboundTraffic = false, supportedDocumentTypes = new[] { "INVOICE", "CREDIT_NOTE", "INVOICE_RESPONSE", "MLR" } })
                : JsonSerializer.Serialize(company);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            var result = await provider.Request(job.Environment, job.Kind == Register ? HttpMethod.Post : HttpMethod.Put,
                job.Kind == Register ? "peppol/registered-participants" : ParticipantPath(profile.Identifier) + "/business-card", content, timeout.Token);
            var succeeded = result.Code == 200;
            var uncertain = result.Code is >= 500 or 408;
            var details = OperationalLogs.Redact(result.Body);
            var secret = await config.Get(job.Environment + ".Password");
            if (secret.Length > 0) details = details.Replace(secret, "[redacted]", StringComparison.Ordinal);
            if (details.Length > 2000) details = details[..2000];
            await Finish(job, succeeded ? "Succeeded" : uncertain ? "OutcomeUnknown" : "Failed",
                succeeded ? job.Kind == Register ? "CompanyRegistrationSucceeded" : "CompanyUpdateSucceeded" : uncertain ? "CompanyOutcomeUnknown" : "CompanyProviderRejected", result.Code, details);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidOperationException or JsonException)
        {
            await Finish(job, submitting ? "OutcomeUnknown" : "Failed", submitting ? "CompanyOutcomeUnknown" : "CompanyCheckFailed", details: ex.GetType().Name);
        }
    }

    public static async Task<bool> Recover(Database db, WorkItem job)
    {
        var prefix = Prefix(job.Id);
        if (await db.Events.AnyAsync(x => x.Action == Result && x.Details.StartsWith(prefix))) { job.State = "Done"; return true; }
        if (!await db.Events.AnyAsync(x => x.Action == Submitted && x.Details.StartsWith(prefix))) return false;
        job.State = "Done";
        db.Audit(null, "recovery", Result, prefix + JsonSerializer.Serialize(new CompanySetupOperation(job.Id, job.Environment, job.Kind, "OutcomeUnknown", "CompanyOutcomeUnknown", null, "", await RequestedTime(db,job))), job.Environment);
        return true;
    }

    private static string ParticipantPath(string identifier) => "peppol/registered-participants/" + Uri.EscapeDataString(identifier);
    private static async Task<DateTimeOffset> RequestedTime(Database database,WorkItem job)
    {
        var prefix=Prefix(job.Id);
        return await database.Events.Where(x=>x.Action==Requested&&x.Details.StartsWith(prefix)).Select(x=>x.TimestampUtc).SingleAsync();
    }
}
