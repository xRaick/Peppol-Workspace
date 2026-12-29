using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;

namespace Peppol.Tests;

internal static class CompanyManagementChecks
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    public static async Task Run(string root, Func<string, Func<Task>, Task> check)
    {
        using var factory = new TestFactory(Path.Combine(root, "company-" + Guid.NewGuid()), "", "");
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Peppol-Client", "desktop-v1");
        var network = factory.Services.GetRequiredService<FakeNetwork>();
        await check("company and webhook management require administrator rights on the server", async () =>
        {
            foreach (var path in new[] { "company/registration", "company/operations/latest", "webhooks/status" })
                Assert((await client.GetAsync("/api/admin/" + path)).StatusCode == HttpStatusCode.Forbidden);
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Test, true, ""))).StatusCode == HttpStatusCode.Forbidden);
            Assert(network.Requests.Count == 0);
        });
        client.DefaultRequestHeaders.Add("X-Test-Admin", "true");
        var values = new Dictionary<string, string>
        {
            ["Company.Identifier"] = TestFactory.Participant, ["Company.Name"] = "Approved Company", ["Company.CountryCode"] = "LU",
            ["Company.ContactFirstName"] = "Test", ["Company.ContactLastName"] = "Contact", ["Company.ContactEmail"] = "contact@company.example",
            ["Company.ContactPhone"] = "+1 202 555 0142", ["Company.ContactLanguage"] = "EN", ["Company.Website"] = "https://company.example",
            ["Company.AdditionalInfo"] = "Test company", ["Webhook.PublicBaseUrl"] = "https://callback.example.com"
        };
        async Task Save(Dictionary<string,string> settings) => Assert((await client.PutAsJsonAsync("/api/admin/settings", new SettingsUpdate(settings))).IsSuccessStatusCode);
        await Save(values);
        async Task<CompanyRegistration> Probe(int code = 404)
        {
            network.Reply(code, code == 200 ? "{\"peppolIdentifier\":\"9938:LU00000101\",\"name\":\"Registered Company\",\"password\":\"must-not-leak\"}" : "{}");
            return (await client.GetFromJsonAsync<CompanyRegistration>("/api/admin/company/registration", Json))!;
        }
        async Task<CompanySetupOperation> Start(string action, string hash, Guid? id = null)
        {
            var result = await client.PostAsJsonAsync("/api/admin/company/" + action, new CompanySetupRequest(id ?? Guid.NewGuid(), DeliveryEnvironment.Test, true, hash));
            Assert(result.StatusCode == HttpStatusCode.Accepted);
            return (await result.Content.ReadFromJsonAsync<CompanySetupOperation>(Json))!;
        }
        async Task Process(Guid id)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x => x.Id == id));
        }
        async Task<CompanySetupOperation> Status(Guid id) => (await client.GetFromJsonAsync<CompanySetupOperation>("/api/admin/company/operations/" + id, Json))!;

        await check("company registration check uses the authenticated participant endpoint and returns a saved-profile hash", async () =>
        {
            var probe = await Probe();
            Assert(probe.State == "CompanyNotRegistered" && probe.ProfileHash.Length == 64 && probe.Environment == DeliveryEnvironment.Test);
            Assert(network.Requests.Last().AbsolutePath.EndsWith("registered-participants/9938%3ALU00000101", StringComparison.Ordinal));
        });
        await check("queued company registration is durable, idempotent and never submitted from the request handler", async () =>
        {
            var probe = await Probe(); var count = network.Requests.Count; var id = Guid.NewGuid();
            var operation = await Start("register", probe.ProfileHash, id);
            Assert(operation.State == "Queued" && (await Start("register", probe.ProfileHash, id)).Id == id && network.Requests.Count == count);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            Assert(await db.Jobs.CountAsync(x => x.Id == id) == 1 && !await db.Documents.AnyAsync());
            Assert((await client.GetFromJsonAsync<CompanySetupOperation>("/api/admin/company/operations/latest", Json))!.Id == id);
        });
        await check("registration submits the four supported receive types and fixed Test company identifier", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash);
            network.Reply(404, "{}"); network.Reply(200, "{\"status\":\"OK\"}");
            await Process(operation.Id);
            using var body = JsonDocument.Parse(network.LastBody); var value = body.RootElement;
            Assert(network.LastMethod == HttpMethod.Post && value.GetProperty("peppolIdentifier").GetString() == TestFactory.Participant && !value.GetProperty("limitedToOutboundTraffic").GetBoolean());
            Assert(value.GetProperty("supportedDocumentTypes").EnumerateArray().Select(x => x.GetString()).SequenceEqual(new[] { "INVOICE", "CREDIT_NOTE", "INVOICE_RESPONSE", "MLR" }));
            Assert((await Status(operation.Id)).State == "Succeeded");
        });
        await check("already registered companies are reused without another registration POST", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash); var count = network.Requests.Count;
            network.Reply(200, "{\"peppolIdentifier\":\"9938:LU00000101\"}"); await Process(operation.Id);
            Assert(network.Requests.Count == count + 1 && (await Status(operation.Id)).Message == "CompanyAlreadyRegistered");
        });
        await check("company information update uses PUT business-card and preserves registration capabilities", async () =>
        {
            var probe = await Probe(200); Assert(probe.State == "CompanyRegistered" && !probe.Details.Contains("must-not-leak"));
            var operation = await Start("update", probe.ProfileHash);
            network.Reply(200, "{\"peppolIdentifier\":\"9938:LU00000101\"}"); network.Reply(200, "{\"peppolIdentifier\":\"9938:LU00000101\"}"); await Process(operation.Id);
            Assert(network.LastMethod == HttpMethod.Put && network.Requests.Last().AbsolutePath.EndsWith("/business-card", StringComparison.Ordinal));
            using var json = JsonDocument.Parse(network.LastBody);
            Assert(json.RootElement.GetProperty("name").GetString() == "Approved Company" && !json.RootElement.TryGetProperty("supportedDocumentTypes", out _));
            Assert((await Status(operation.Id)).Message == "CompanyUpdateSucceeded");
        });
        await check("company actions require confirmation and reject stale saved details", async () =>
        {
            var probe = await Probe(); var count = network.Requests.Count;
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Test, false, probe.ProfileHash))).StatusCode == HttpStatusCode.BadRequest);
            await Save(new() { ["Company.Name"] = "Changed Company" });
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Test, true, probe.ProfileHash))).StatusCode == HttpStatusCode.BadRequest);
            Assert(network.Requests.Count == count); await Save(values);
        });
        await check("company jobs use the approved snapshot after later settings edits", async () =>
        {
            var operation = await Start("update", (await Probe(200)).ProfileHash);
            await Save(new() { ["Company.Name"] = "Later unapproved name" });
            network.Reply(200, "{\"peppolIdentifier\":\"9938:LU00000101\"}"); network.Reply(200, "{\"peppolIdentifier\":\"9938:LU00000101\"}"); await Process(operation.Id);
            Assert(network.LastBody.Contains("Approved Company") && !network.LastBody.Contains("Later unapproved name")); await Save(values);
        });
        await check("development rejects Live company actions and other Test participant identifiers", async () =>
        {
            var probe = await Probe(); var count = network.Requests.Count;
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Live, true, probe.ProfileHash))).StatusCode == HttpStatusCode.BadRequest);
            await Save(new() { ["Company.Identifier"] = "9938:LU00000000" });
            Assert((await client.GetAsync("/api/admin/company/registration")).StatusCode == HttpStatusCode.BadRequest);
            Assert(network.Requests.Count == count); await Save(values);
        });
        await check("incomplete company contacts are rejected before queueing", async () =>
        {
            await Save(new() { ["Company.ContactEmail"] = "invalid" }); var probe = await Probe();
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Test, true, probe.ProfileHash))).StatusCode == HttpStatusCode.BadRequest);
            await Save(values);
        });
        await check("company contact language follows the documented Digiteal values independently of UI language", async () =>
        {
            await Save(new() { ["Company.ContactLanguage"] = "DE" }); var probe = await Probe();
            Assert((await client.PostAsJsonAsync("/api/admin/company/register", new CompanySetupRequest(Guid.NewGuid(), DeliveryEnvironment.Test, true, probe.ProfileHash))).StatusCode == HttpStatusCode.BadRequest);
            await Save(values);
        });
        await check("registration outage never enables a mutation", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash); var count = network.Requests.Count;
            network.Reply(503, "{}"); await Process(operation.Id);
            Assert(network.Requests.Count == count + 1 && (await Status(operation.Id)).State == "Failed");
        });
        await check("ambiguous registration submission is retained without automatic resubmission", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash);
            network.Reply(404, "{}"); // The unexpected next request simulates a broken connection while submitting.
            await Process(operation.Id); Assert((await Status(operation.Id)).State == "OutcomeUnknown");
            var count = network.Requests.Count; await Process(operation.Id);
            Assert(network.Requests.Count == count);
        });
        await check("worker restart preserves a company submission boundary", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash);
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<Database>(); var job = (await db.Jobs.FindAsync(operation.Id))!;
                job.State = "Running"; job.LeaseUtc = DateTimeOffset.UtcNow.AddHours(-1);
                db.Audit(null, "test", "Company setup submission started", operation.Id.ToString("D") + "|" + TestFactory.Participant, DeliveryEnvironment.Test);
                await db.SaveChangesAsync(); await QueueWorker.Recover(db);
                Assert(job.State == "Done");
            }
            Assert((await Status(operation.Id)).State == "OutcomeUnknown");
        });
        await check("provider errors are sanitized in the durable company result", async () =>
        {
            var operation = await Start("register", (await Probe()).ProfileHash);
            network.Reply(404, "{}"); network.Reply(400, "test-only"); await Process(operation.Id);
            var result = await Status(operation.Id); Assert(result.State == "Failed" && !result.Details.Contains("test-only"));
        });
        await check("webhook status exposes subscriptions while withholding the provider password", async () =>
        {
            network.Reply(200, "{\"login\":\"callback\",\"password\":\"never-return-this\",\"webHooks\":[{\"type\":\"PEPPOL_DOCUMENT_RECEIVED\",\"url\":\"https://callback.example.com/webhooks/test\"}]}");
            var response = await client.GetAsync("/api/admin/webhooks/status"); var text = await response.Content.ReadAsStringAsync();
            Assert(response.IsSuccessStatusCode && text.Contains("webhooks/test") && !text.Contains("never-return-this"));
        });
        await check("webhook setup rejects a changed environment and a duplicated callback path", async () =>
        {
            var count = network.Requests.Count;
            Assert((await client.PostAsJsonAsync("/api/admin/webhooks/configure", new WebhookApproval(true, DeliveryEnvironment.Live))).StatusCode == HttpStatusCode.BadRequest);
            await Save(new() { ["Webhook.PublicBaseUrl"] = "https://callback.example.com/webhooks/test" });
            Assert((await client.PostAsJsonAsync("/api/admin/webhooks/configure", new WebhookApproval(true, DeliveryEnvironment.Test))).StatusCode == HttpStatusCode.BadRequest);
            Assert(network.Requests.Count == count); await Save(values);
        });
        await check("company setup uses only Test API destinations and creates no invoice activity", async () =>
        {
            Assert(network.Requests.All(x => x.Host == "api-test.digiteal.eu"));
            using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<Database>();
            Assert(!await db.Documents.AnyAsync() && !await db.Events.AnyAsync(x => x.DocumentId != null));
            var settings = await client.GetFromJsonAsync<Dictionary<string,string>>("/api/admin/settings");
            Assert(!settings!.Keys.Any(Configuration.Secret) && settings["Company.ContactEmail"] == values["Company.ContactEmail"]);
        });
    }
    private static void Assert(bool condition) { if (!condition) throw new InvalidOperationException("Company management assertion failed."); }
}
