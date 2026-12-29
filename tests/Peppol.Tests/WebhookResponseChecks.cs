using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;

namespace Peppol.Tests;

internal static class WebhookResponseChecks
{
    public static async Task Run(string root, Func<string, Func<Task>, Task> check)
    {
        using var factory = new TestFactory(Path.Combine(root, "webhook-responses-" + Guid.NewGuid()), "", "");
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Peppol-Client", "desktop-v1");
        client.DefaultRequestHeaders.Add("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("provider:a-long-test-webhook-password")));
        var network = factory.Services.GetRequiredService<FakeNetwork>();

        async Task<SendAttempt> Seed(string? number = null, DeliveryEnvironment environment = DeliveryEnvironment.Test)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            var document = new StoredDocument
            {
                Number = number ?? "RESPONSE-" + Guid.NewGuid().ToString("N"), Environment = environment,
                Direction = "Outgoing", Sender = TestFactory.Participant, Recipient = "9938:LU00000000",
                OriginalHash = Guid.NewGuid().ToString("N"), State = DocumentState.Delivered
            };
            var attempt = new SendAttempt { DocumentId = document.Id, Environment = environment, OperationId = Guid.NewGuid().ToString(), ProviderDocumentId = Guid.NewGuid().ToString(), Status = "Delivered" };
            db.Documents.Add(document);
            db.Attempts.Add(attempt);
            await db.SaveChangesAsync();
            return attempt;
        }
        async Task<Guid> Queue(object payload)
        {
            var response = await client.PostAsJsonAsync("/webhooks/test", payload);
            Assert(response.StatusCode == HttpStatusCode.OK);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            return (await db.Inbox.OrderByDescending(x => x.ReceivedUtc).FirstAsync()).Id;
        }
        async Task Process(Guid inbox)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            await scope.ServiceProvider.GetRequiredService<Processing>().Run(await db.Jobs.SingleAsync(x => x.ReferenceId == inbox));
        }
        async Task<StoredDocument> Document(SendAttempt attempt)
        {
            using var scope = factory.Services.CreateScope();
            return (await scope.ServiceProvider.GetRequiredService<Database>().Documents.FindAsync(attempt.DocumentId))!;
        }
        object Generic(string xml) => new { changeType = "PEPPOL_DOCUMENT_RECEIVED", peppolFileContent = Encode(xml) };

        await check("configured subscriptions already include generic, MLR and Invoice Response callbacks", async () =>
        {
            client.DefaultRequestHeaders.Add("X-Test-Admin", "true");
            Assert((await client.PutAsJsonAsync("/api/admin/settings", new SettingsUpdate(new() { ["Webhook.PublicBaseUrl"] = "https://callback.example.com" }))).IsSuccessStatusCode);
            network.Reply(200, "{}");
            Assert((await client.PostAsJsonAsync("/api/admin/webhooks/configure", new SendApproval(true))).IsSuccessStatusCode);
            using var body = JsonDocument.Parse(network.LastBody);
            var subscriptions = body.RootElement.GetProperty("webHooks").EnumerateArray().ToArray();
            Assert(new[] { "PEPPOL_DOCUMENT_RECEIVED", "PEPPOL_MLR_RECEIVED", "PEPPOL_INVOICE_RESPONSE_RECEIVED" }.All(type => subscriptions.Any(x => x.GetProperty("type").GetString() == type && x.GetProperty("url").GetString()!.EndsWith("/webhooks/test", StringComparison.Ordinal))));
        });
        await check("generic enveloped Invoice Response updates business status and archives its exact bytes", async () =>
        {
            var attempt = await Seed();
            var xml = "<StandardBusinessDocument>" + Response("invoice_response", attempt.Id.ToString(), "AP") + "</StandardBusinessDocument>";
            var inbox = await Queue(Generic(xml));
            await Process(inbox);
            var document = await Document(attempt);
            Assert(document.State == DocumentState.Delivered && document.BusinessStatus == "BusinessAccepted");
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            Assert(!await db.Documents.AnyAsync(x => x.Direction == "Incoming"));
            var artifact = await db.Artifacts.SingleAsync(x => x.DocumentId == attempt.DocumentId && x.Kind == "ProviderDocument");
            Assert(Encoding.UTF8.GetString(await scope.ServiceProvider.GetRequiredService<Archive>().Read(artifact)) == xml);
            Assert((await db.Inbox.FindAsync(inbox))!.DocumentId == attempt.DocumentId);
        });
        await check("generic response uses the original document reference, not the response message ID", async () =>
        {
            var attempt = await Seed();
            var document = await Document(attempt);
            var xml = Response("invoice_response", document.Number, "RE");
            var inbox = await Queue(new { changeType = "PEPPOL_DOCUMENT_RECEIVED", integratorDocumentId = Guid.NewGuid(), peppolInstanceIdentifier = Guid.NewGuid(), peppolFileContent = Encode(xml) });
            await Process(inbox);
            Assert((await Document(attempt)).BusinessStatus == "BusinessRejected");
            using var scope = factory.Services.CreateScope();
            Assert((await scope.ServiceProvider.GetRequiredService<Database>().Attempts.FindAsync(attempt.Id))!.ProviderDocumentId == attempt.ProviderDocumentId);
        });
        await check("generic MLR archives technical rejection without changing delivery or business acceptance", async () =>
        {
            var attempt = await Seed();
            await Process(await Queue(Generic(Response("invoice_response", attempt.Id.ToString(), "AP"))));
            await Process(await Queue(Generic(Response("mlr", attempt.Id.ToString(), "RE"))));
            var document = await Document(attempt);
            Assert(document.State == DocumentState.Delivered && document.BusinessStatus == "BusinessAccepted");
            using var scope = factory.Services.CreateScope();
            var audit = await scope.ServiceProvider.GetRequiredService<Database>().Events.SingleAsync(x => x.DocumentId == attempt.DocumentId && x.Action == "MLR_RECEIVED");
            Assert(audit.Details.Contains("RE") && audit.Details.Contains("Example response detail"));
        });
        await check("legacy MLR and Invoice Response formats remain supported", async () =>
        {
            var attempt = await Seed();
            foreach (var type in new[] { "MLR", "INVOICE_RESPONSE" })
                await Process(await Queue(new { changeType = "PEPPOL_" + type + "_RECEIVED", operationId = attempt.OperationId, peppolFileContent = Encode(Response(type == "MLR" ? "mlr" : "invoice_response", attempt.Id.ToString(), "AP")) }));
            Assert((await Document(attempt)).BusinessStatus == "BusinessAccepted");
        });
        await check("multipart generic responses retain the uploaded document and are processed", async () =>
        {
            var attempt = await Seed();
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent("PEPPOL_DOCUMENT_RECEIVED"), "changeType");
            form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(Response("invoice_response", attempt.Id.ToString(), "AP"))), "document", "response.xml");
            Assert((await client.PostAsync("/webhooks/test", form)).IsSuccessStatusCode);
            Guid inbox;
            using (var scope = factory.Services.CreateScope()) inbox = (await scope.ServiceProvider.GetRequiredService<Database>().Inbox.OrderByDescending(x => x.ReceivedUtc).FirstAsync()).Id;
            await Process(inbox);
            Assert((await Document(attempt)).BusinessStatus == "BusinessAccepted");
        });
        await check("duplicate response callbacks create one durable job", async () =>
        {
            var attempt = await Seed();
            var payload = Generic(Response("invoice_response", attempt.Id.ToString(), "AP"));
            var inbox = await Queue(payload);
            Assert((await client.PostAsJsonAsync("/webhooks/test", payload)).IsSuccessStatusCode);
            await Process(inbox);
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            Assert(await db.Jobs.CountAsync(x => x.ReferenceId == inbox) == 1 && await db.Events.CountAsync(x => x.DocumentId == attempt.DocumentId && x.Action == "INVOICE_RESPONSE_RECEIVED") == 1);
        });
        await check("late and equal-time Invoice Responses preserve the newer business status", async () =>
        {
            var attempt = await Seed();
            await Process(await Queue(Generic(Response("invoice_response", attempt.Id.ToString(), "PD", "12:00:00Z"))));
            await Process(await Queue(Generic(Response("invoice_response", attempt.Id.ToString(), "AB", "09:00:00Z"))));
            await Process(await Queue(Generic(Response("invoice_response", attempt.Id.ToString(), "RE", "12:00:00Z"))));
            Assert((await Document(attempt)).BusinessStatus == "BusinessPaid");
        });
        await check("unknown business response codes are archived without claiming acceptance", async () =>
        {
            var attempt = await Seed();
            await Process(await Queue(Generic(Response("invoice_response", attempt.Id.ToString(), "UNKNOWN"))));
            Assert((await Document(attempt)).BusinessStatus == "");
        });
        await check("downloaded response checksum and expired-link renewal preserve evidence without forwarding API credentials", async () =>
        {
            var attempt = await Seed();
            var xml = Response("invoice_response", attempt.Id.ToString(), "AP");
            var count = network.Requests.Count;
            network.Reply(410, "");
            network.Reply(200, "{\"download\":{\"url\":\"https://api-test.digiteal.eu/download/renewed\"}}");
            network.Reply(200, xml);
            var inbox = await Queue(new { changeType = "PEPPOL_DOCUMENT_RECEIVED", documentUuid = Guid.NewGuid(), download = new { url = "https://api-test.digiteal.eu/download/expired", checksum = new { sha256 = Archive.Hash(Encoding.UTF8.GetBytes(xml)) } } });
            await Process(inbox);
            Assert(network.Requests.Count == count + 3 && network.Authorizations[count] == null && network.Authorizations[count + 1] != null && network.Authorizations[count + 2] == null);
            Assert((await Document(attempt)).BusinessStatus == "BusinessAccepted");
        });
        await check("Digiteal Base64 SHA-256 accepts exact incoming invoice bytes and preserves duplicate evidence", async () =>
        {
            var xml=File.ReadAllText("samples/TEST-Invoice.xml");
            var bytes=Encoding.UTF8.GetBytes(xml);
            var digest=Convert.ToBase64String(SHA256.HashData(bytes));
            network.Reply(200,xml);
            var inbox=await Queue(new { changeType="PEPPOL_DOCUMENT_RECEIVED", digitealDocumentId=Guid.NewGuid(), receiver=new {scheme="iso6523-actorid-upis",value="9938:lu00000101"}, download=new {url="https://api-test.digiteal.eu/download/base64-invoice",size=bytes.Length,checksum=new {sha256=digest}} });
            await Process(inbox);
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            var notification=await db.Inbox.SingleAsync(x=>x.Id==inbox);
            Assert(notification.DocumentId!=null);
            var document=await db.Documents.SingleAsync(x=>x.Id==notification.DocumentId);
            Assert(document.Direction=="Incoming"&&document.State==DocumentState.Received&&document.OriginalHash==Archive.Hash(bytes));
            network.Reply(200,xml);
            await Process(inbox);
            Assert(await db.Documents.CountAsync(x=>x.Direction=="Incoming"&&x.OriginalHash==document.OriginalHash)==1);
        });
        await check("Base64 SHA-256 response checks reject changed bytes and case-altered digests", async () =>
        {
            var attempt=await Seed();
            var xml=Response("invoice_response",attempt.Id.ToString(),"AP");
            var digest=Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(xml)));
            await Reject<InvalidDataException>(()=>ProcessQueued(new {changeType="PEPPOL_DOCUMENT_RECEIVED",peppolFileContent=Encode(xml+" "),download=new {checksum=new {sha256=digest}}}));
            var altered=new string(digest.Select(c=>char.IsAsciiLetterUpper(c)?char.ToLowerInvariant(c):char.IsAsciiLetterLower(c)?char.ToUpperInvariant(c):c).ToArray());
            await Reject<InvalidDataException>(()=>ProcessQueued(new {changeType="PEPPOL_DOCUMENT_RECEIVED",peppolFileContent=Encode(xml),download=new {checksum=new {sha256=altered}}}));
            Assert((await Document(attempt)).BusinessStatus=="");
            await ProcessQueued(new {changeType="PEPPOL_DOCUMENT_RECEIVED",peppolFileContent=Encode(xml),download=new {checksum=new {sha256=digest}}});
            Assert((await Document(attempt)).BusinessStatus=="BusinessAccepted");
        });
        await check("failed response download remains retryable across processor scopes", async () =>
        {
            var attempt = await Seed();
            network.Reply(503, "");
            var inbox = await Queue(new { changeType = "PEPPOL_MLR_RECEIVED", operationId = attempt.OperationId, download = new { url = "https://api-test.digiteal.eu/download/retry" } });
            await Reject<HttpRequestException>(() => Process(inbox));
            network.Reply(200, Response("mlr", attempt.Id.ToString(), "AP"));
            await Process(inbox);
            using var scope = factory.Services.CreateScope();
            Assert((await scope.ServiceProvider.GetRequiredService<Database>().Jobs.SingleAsync(x => x.ReferenceId == inbox)).State == "Done");
        });
        await check("response downloads refuse external hosts and redirects", async () =>
        {
            var before = network.Requests.Count;
            var external = await Queue(new { changeType = "PEPPOL_DOCUMENT_RECEIVED", download = new { url = "https://external.example/response.xml" } });
            await Reject<InvalidOperationException>(() => Process(external));
            Assert(network.Requests.Count == before);
            network.Reply(302, "");
            var redirected = await Queue(new { changeType = "PEPPOL_DOCUMENT_RECEIVED", download = new { url = "https://api-test.digiteal.eu/download/redirect" } });
            await Reject<HttpRequestException>(() => Process(redirected));
            Assert(network.Requests.Count == before + 1);
        });
        await check("checksum failures preserve the original business and delivery states", async () =>
        {
            var attempt = await Seed();
            var inbox = await Queue(new { changeType = "PEPPOL_DOCUMENT_RECEIVED", peppolFileContent = Encode(Response("invoice_response", attempt.Id.ToString(), "AP")), download = new { checksum = new { sha256 = "BAD" } } });
            await Reject<InvalidDataException>(() => Process(inbox));
            Assert((await Document(attempt)).State == DocumentState.Delivered && (await Document(attempt)).BusinessStatus == "");
        });
        await check("wrong company receiver and wrong Invoice Response sender are rejected", async () =>
        {
            var attempt = await Seed();
            foreach (var party in new[] { "ReceiverParty", "SenderParty" })
            {
                var xml = XDocument.Parse(Response("invoice_response", attempt.Id.ToString(), "AP"));
                xml.Root!.Element(Ubl.Cac + party)!.Element(Ubl.Cbc + "EndpointID")!.Value = "LU99999999";
                await Reject<InvalidDataException>(() => ProcessQueued(Generic(xml.ToString())));
            }
        });
        async Task ProcessQueued(object payload) => await Process(await Queue(payload));
        await check("Test responses cannot correlate to Live attempts", async () =>
        {
            var live = await Seed(environment: DeliveryEnvironment.Live);
            await Reject<InvalidDataException>(() => ProcessQueued(Generic(Response("invoice_response", live.Id.ToString(), "AP"))));
            Assert((await Document(live)).BusinessStatus == "");
        });
        await check("unmatched response can be reconciled later without creating an invoice", async () =>
        {
            var reference = Guid.NewGuid().ToString();
            var inbox = await Queue(Generic(Response("invoice_response", reference, "AP")));
            await Reject<InvalidDataException>(() => Process(inbox));
            var attempt = await Seed();
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<Database>();
                (await db.Attempts.FindAsync(attempt.Id))!.ProviderDocumentId = reference;
                await db.SaveChangesAsync();
            }
            await Process(inbox);
            Assert((await Document(attempt)).BusinessStatus == "BusinessAccepted");
        });
        await check("ambiguous invoice numbers are retained for review", async () =>
        {
            var number = Guid.NewGuid().ToString();
            await Seed(number); await Seed(number);
            await Reject<InvalidDataException>(() => ProcessQueued(Generic(Response("invoice_response", number, "AP"))));
        });
        await check("conflicting legacy correlation keys cannot update either invoice", async () =>
        {
            var first = await Seed(); var second = await Seed();
            await Reject<InvalidDataException>(() => ProcessQueued(new { changeType = "PEPPOL_INVOICE_RESPONSE_RECEIVED", operationId = first.OperationId, integratorDocumentId = second.Id, peppolFileContent = Encode(Response("invoice_response", first.Id.ToString(), "AP")) }));
            Assert((await Document(first)).BusinessStatus == "" && (await Document(second)).BusinessStatus == "");
        });
        await check("MLR ReferenceID correlation is supported", async () =>
        {
            var attempt = await Seed();
            var xml = XDocument.Parse(Response("mlr", attempt.ProviderDocumentId, "AP"));
            var entry = xml.Root!.Element(Ubl.Cac + "DocumentResponse")!;
            entry.Element(Ubl.Cac + "DocumentReference")!.Remove();
            entry.Element(Ubl.Cac + "Response")!.AddFirst(new XElement(Ubl.Cbc + "ReferenceID", attempt.ProviderDocumentId));
            await ProcessQueued(Generic(xml.ToString()));
            using var scope = factory.Services.CreateScope();
            Assert(await scope.ServiceProvider.GetRequiredService<Database>().Events.AnyAsync(x => x.DocumentId == attempt.DocumentId && x.Action == "MLR_RECEIVED"));
        });
        await check("legacy response type must match the actual UBL customization", async () =>
        {
            var attempt = await Seed();
            await Reject<InvalidDataException>(() => ProcessQueued(new { changeType = "PEPPOL_MLR_RECEIVED", operationId = attempt.OperationId, peppolFileContent = Encode(Response("invoice_response", attempt.Id.ToString(), "AP")) }));
            Assert((await Document(attempt)).BusinessStatus == "");
        });
        await check("MLR with multiple document references attaches evidence to every matching invoice", async () =>
        {
            var first = await Seed(); var second = await Seed();
            var xml = XDocument.Parse(Response("mlr", first.Id.ToString(), "AP"));
            xml.Root!.Add(XDocument.Parse(Response("mlr", second.Id.ToString(), "RE")).Root!.Element(Ubl.Cac + "DocumentResponse"));
            await ProcessQueued(Generic(xml.ToString()));
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Database>();
            Assert(await db.Artifacts.CountAsync(x => (x.DocumentId == first.DocumentId || x.DocumentId == second.DocumentId) && x.Kind == "ProviderDocument") == 2);
        });
    }

    private static string Encode(string xml) => Convert.ToBase64String(Encoding.UTF8.GetBytes(xml));
    private static string Response(string type, string reference, string code, string time = "10:00:00Z")
    {
        XNamespace ns = "urn:oasis:names:specification:ubl:schema:xsd:ApplicationResponse-2";
        XElement Party(string name) => new(Ubl.Cac + name, new XElement(Ubl.Cbc + "EndpointID", new XAttribute("schemeID", "9938"), "LU00000101"));
        return new XElement(ns + "ApplicationResponse", new XElement(Ubl.Cbc + "CustomizationID", "urn:fdc:peppol.eu:poacc:trns:" + type + ":3"),
            new XElement(Ubl.Cbc + "ID", Guid.NewGuid()), new XElement(Ubl.Cbc + "IssueDate", "2026-11-09"), new XElement(Ubl.Cbc + "IssueTime", time),
            Party("SenderParty"), Party("ReceiverParty"),
            new XElement(Ubl.Cac + "DocumentResponse", new XElement(Ubl.Cac + "Response", new XElement(Ubl.Cbc + "ResponseCode", code), new XElement(Ubl.Cbc + "Description", "Example response detail")),
                new XElement(Ubl.Cac + "DocumentReference", new XElement(Ubl.Cbc + "ID", reference)))).ToString();
    }
    private static void Assert(bool value) { if (!value) throw new InvalidOperationException("Webhook response assertion failed."); }
    private static async Task Reject<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }
}
