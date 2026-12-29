using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class PresentationChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        void Assert(bool condition){if(!condition)throw new InvalidOperationException("Document presentation check failed.");}
        await check("invoice preview parses archived amounts, parties, lines, references and payment without changing bytes",()=>
        {
            var bytes=File.ReadAllBytes("samples/TEST-Invoice-Discount.xml");var hash=Archive.Hash(bytes);var invoice=InvoiceReader.Read(bytes);
            Assert(invoice.Lines.Count==2&&invoice.Customer.Identifier==TestFactory.Participant&&invoice.Totals.Any(x=>x.Label=="AllowanceTotalAmount"&&x.Value=="55.00")&&invoice.Totals.Any(x=>x.Label=="PayableAmount"&&x.Value=="579.15")&&invoice.References.Any(x=>x.Label=="OrderReference")&&Archive.Hash(bytes)==hash);return Task.CompletedTask;
        });
        await check("preview handles credit quantities and rejects DTDs and non-UBL namespaces",()=>
        {
            var xml=Ubl.Parse(File.ReadAllBytes("samples/TEST-Invoice.xml"));
            foreach(var node in xml.Descendants().Where(x=>x.Name.LocalName is "Invoice" or "InvoiceLine" or "InvoicedQuantity").ToArray())node.Name=node.Name.LocalName switch{"Invoice"=>XName.Get("CreditNote","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2"),"InvoiceLine"=>Ubl.Cac+"CreditNoteLine",_=>Ubl.Cbc+"CreditedQuantity"};
            xml.Root!.SetAttributeValue("xmlns","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
            var credit=InvoiceReader.Read(Encoding.UTF8.GetBytes(xml.ToString()));Assert(credit.Kind=="CreditNote"&&credit.Lines.Count>0&&credit.Lines[0].Quantity.Length>0);
            try{InvoiceReader.Read(Encoding.UTF8.GetBytes("<!DOCTYPE Invoice [<!ENTITY x SYSTEM 'file:///C:/Windows/win.ini'>]><Invoice>&x;</Invoice>"));throw new InvalidOperationException("DTD accepted");}catch(System.Xml.XmlException){}
            try{InvoiceReader.Read(Encoding.UTF8.GetBytes("<Invoice/>"));throw new InvalidOperationException("Namespace accepted");}catch(InvalidDataException){}
            return Task.CompletedTask;
        });
        using var factory=new TestFactory(Path.Combine(root,"presentation-"+Guid.NewGuid()),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        await check("document detail exposes structured original preview while retaining legacy text and archive integrity checks",async()=>
        {
            using var scope=factory.Services.CreateScope();var document=new StoredDocument{Number="PREVIEW-API",Environment=DeliveryEnvironment.Test,Direction="Outgoing",Preview="Legacy preview"};var db=scope.ServiceProvider.GetRequiredService<Database>();db.Documents.Add(document);var artifact=await scope.ServiceProvider.GetRequiredService<Archive>().Add(document,"original.xml","Original",File.ReadAllBytes("samples/TEST-Invoice.xml"));await db.SaveChangesAsync();
            var detail=await client.GetFromJsonAsync<DocumentDetail>($"/api/documents/{document.Id}",ApiClientOptions());Assert(detail?.Invoice?.Supplier.Identifier==TestFactory.Participant&&detail.Preview=="Legacy preview");
            File.AppendAllText(scope.ServiceProvider.GetRequiredService<Archive>().Resolve(artifact.Key)," ");
            var damaged=await client.GetFromJsonAsync<DocumentDetail>($"/api/documents/{document.Id}",ApiClientOptions());Assert(damaged?.Invoice==null&&damaged?.PreviewIssue=="PreviewUnavailable");
        });
        await check("Data Protection keys persist encrypted with Windows DPAPI and decrypt across provider restart",()=>
        {
            var provider=factory.Services.GetRequiredService<IDataProtectionProvider>();var protectedValue=provider.CreateProtector("restart-check").Protect("test-only-value");
            var options=factory.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;var repository=(FileSystemXmlRepository)options.XmlRepository!;var files=Directory.GetFiles(repository.Directory.FullName,"key-*.xml");Assert(files.Length>0&&files.All(x=>File.ReadAllText(x).Contains("encryptedSecret")));
            var services=new ServiceCollection();services.AddDataProtection().SetApplicationName("Peppol.Workspace.Server").PersistKeysToFileSystem(repository.Directory).ProtectKeysWithDpapi(true);using var restarted=services.BuildServiceProvider();Assert(restarted.GetRequiredService<IDataProtectionProvider>().CreateProtector("restart-check").Unprotect(protectedValue)=="test-only-value");return Task.CompletedTask;
        });
        await check("framework warnings retain Warning severity and are not labelled application errors",()=>
        {
            var logger=factory.Services.GetRequiredService<ILoggerFactory>().CreateLogger("PresentationWarningCheck");logger.LogWarning("Expected isolated warning");var rows=factory.Services.GetRequiredService<OperationalLogs>().Read(DeliveryEnvironment.Test,DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddMinutes(1),"Warning","PresentationWarningCheck",null);Assert(rows.Any(x=>x.Message=="RuntimeWarning"));return Task.CompletedTask;
        });
    }
    private static System.Text.Json.JsonSerializerOptions ApiClientOptions(){var options=new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());return options;}
}
