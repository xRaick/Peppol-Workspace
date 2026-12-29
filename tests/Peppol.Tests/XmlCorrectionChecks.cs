using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Desktop;
using Peppol.Infrastructure;

namespace Peppol.Tests;

internal static class XmlCorrectionChecks
{
    private static readonly XNamespace Cac=Ubl.Cac;
    private static readonly XNamespace Cbc=Ubl.Cbc;

    public static async Task Run(string root,string java,string jar,Func<string,Func<Task>,Task> check)
    {
        var source=Fixture();
        var profile=new RegistrationProfile(TestFactory.Participant,"Example Supplier","B00042");
        await check("registration repair is opt-in and limited to the configured supplier",()=>
        {
            foreach (var options in new RegistrationProfile?[]{null,profile with{Identifier="9938:LU99999999"},profile with{SupplierName="Other"},profile with{RegistrationNumber=""}})
            {
                var result=UblCorrections.Propose(source,options);
                Assert(result.Changes.Count==4 && SellerRegistration(Ubl.Parse(result.Xml!)).Value=="LU00000101");
            }
            return Task.CompletedTask;
        });
        await check("five approved UBL repairs preserve tax codes, amounts, endpoint IDs and every unrelated XML node",()=>
        {
            var proposal=UblCorrections.Propose(source,profile);
            Assert(proposal.Changes.Select(x=>x.Rule).SequenceEqual(new[]{"LU-RCS-001","UBL-CR-678","UBL-CR-679","UBL-CR-679","UBL-CR-679"}));
            var expected=Ubl.Parse(source);
            SellerRegistration(expected).Value="B00042";
            CategoryIds(expected).Attributes("schemeID").Remove();
            Assert(XNode.DeepEquals(expected.Root,Ubl.Parse(proposal.Xml!).Root));
            Assert(UblCorrections.Propose(proposal.Xml!,profile).Changes.Count==0);
            return Task.CompletedTask;
        });
        await check("XML repairs reject signed and non-Billing input; unfamiliar registration numbers need manual review",()=>
        {
            var doc=Ubl.Parse(source);
            doc.Root!.Add(new XElement(XName.Get("Signature","http://www.w3.org/2000/09/xmldsig#")));
            Assert(UblCorrections.Propose(Bytes(doc),profile) is {Xml:null,Notice:"XmlRepairSigned"});
            doc=Ubl.Parse(source);doc.Root!.Element(Cbc+"CustomizationID")!.Value="urn:example:custom";
            Assert(UblCorrections.Propose(Bytes(doc),profile) is {Xml:null,Notice:"XmlRepairUnsupported"});
            doc=Ubl.Parse(source);SellerRegistration(doc).Value="B00001";
            var review=UblCorrections.Propose(Bytes(doc),profile);
            Assert(review.Notice=="XmlRepairRegistrationReview"&&review.Changes.Count==4&&SellerRegistration(Ubl.Parse(review.Xml!)).Value=="B00001");
            doc=Ubl.Parse(source);SellerRegistration(doc).Remove();
            Assert(SellerRegistration(Ubl.Parse(UblCorrections.Propose(Bytes(doc),profile).Xml!)).Value=="B00042");
            return Task.CompletedTask;
        });
        await check("credit note XML repairs apply the same tax category rules",()=>
        {
            var credit=Ubl.Parse(source);
            credit.Root!.Name=XName.Get("CreditNote","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2");
            credit.Root.SetAttributeValue("xmlns",credit.Root.Name.NamespaceName);
            foreach(var line in credit.Root.Elements(Cac+"InvoiceLine"))line.Name=Cac+"CreditNoteLine";
            Assert(UblCorrections.Propose(Bytes(credit),profile).Changes.Count==5);
            return Task.CompletedTask;
        });

        using var factory=new TestFactory(Path.Combine(root,"xml-corrections"),java,jar);
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");
        Guid id;
        using(var form=new MultipartFormDataContent())
        {
            form.Add(new ByteArrayContent(source),"files","navision-rcs.xml");
            using var response=await client.PostAsync("/api/documents",form);
            response.EnsureSuccessStatusCode();
            id=(await response.Content.ReadFromJsonAsync<List<ImportResult>>())!.Single().Id;
        }
        var detailPath=$"/api/documents/{id}";
        var path=$"/api/documents/{id}/xml-corrections";
        await check("XML corrections wait for first validation and use authorized outgoing drafts only",async()=>
        {
            Assert((await client.GetFromJsonAsync<DocumentDetail>(detailPath,ApiClient.Json)) is {ValidationPending:true,CanRepairXml:false});
            Assert((await client.GetAsync(path)).StatusCode==HttpStatusCode.BadRequest);
            client.DefaultRequestHeaders.Add("X-Test-Anonymous","true");
            Assert((await client.GetAsync(path)).StatusCode==HttpStatusCode.Unauthorized);
            client.DefaultRequestHeaders.Remove("X-Test-Anonymous");
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            // The worker can save the validation result just before finishing the job.
            var outgoing=(await db.Documents.FindAsync(id))!;
            outgoing.State=DocumentState.Ready;await db.SaveChangesAsync();
            Assert((await client.GetFromJsonAsync<DocumentDetail>(detailPath,ApiClient.Json)) is {ValidationPending:true,CanRepairXml:false});
            outgoing.State=DocumentState.Imported;await db.SaveChangesAsync();
            var incoming=new StoredDocument{Direction="Incoming",State=DocumentState.Received,OriginalHash=Guid.NewGuid().ToString()};
            db.Documents.Add(incoming);await db.SaveChangesAsync();
            Assert((await client.GetFromJsonAsync<DocumentDetail>($"/api/documents/{incoming.Id}",ApiClient.Json)) is {ValidationPending:false,CanRepairXml:false});
            Assert((await client.GetAsync($"/api/documents/{incoming.Id}/xml-corrections")).StatusCode==HttpStatusCode.BadRequest);
        });
        if (java.Length==0||jar.Length==0) return;

        await check("repair approval is bound to the reviewed XML and queues validation without submitting an invoice",async()=>
        {
            await Validate(factory,id);
            Assert((await client.GetFromJsonAsync<DocumentDetail>(detailPath,ApiClient.Json)) is {ValidationPending:false,CanRepairXml:true});
            var review=(await client.GetFromJsonAsync<XmlCorrectionReview>(path))!;
            Assert(review.Changes.Count==5&&review.SourceSha256==Archive.Hash(source));
            var approval=new XmlCorrectionApproval(true,review.SourceSha256,review.CorrectedSha256);
            Assert((await client.PostAsJsonAsync(path,approval with{Confirmed=false})).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PostAsJsonAsync(path,approval with{CorrectedSha256="stale"})).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PostAsJsonAsync(path,approval)).IsSuccessStatusCode);
            Assert((await client.GetFromJsonAsync<DocumentDetail>(detailPath,ApiClient.Json)) is {ValidationPending:true,CanRepairXml:false});
            Assert((await client.PostAsJsonAsync(path,approval)).StatusCode==HttpStatusCode.BadRequest);
            Assert((await client.PostAsJsonAsync($"/api/documents/{id}/send",new SendApproval(true))).StatusCode==HttpStatusCode.BadRequest);

            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            var archive=scope.ServiceProvider.GetRequiredService<Archive>();
            Assert((await db.Documents.FindAsync(id))!.State==DocumentState.Imported);
            Assert(await db.Jobs.CountAsync(job=>job.ReferenceId==id&&job.Kind=="Validate"&&job.State=="Ready")==1);
            Assert(await db.Events.CountAsync(item=>item.DocumentId==id&&item.Action=="XML corrections approved")==1);
            Assert((await archive.Read(await archive.Of(id,"Original"))).SequenceEqual(source));
            Assert((await archive.Of(id,"CorrectedXml")).Sha256==review.CorrectedSha256);
            Assert(!await db.Attempts.AnyAsync(attempt=>attempt.DocumentId==id));
            Assert(factory.Services.GetRequiredService<FakeNetwork>().Requests.Count==0);
        });
        await check("PHIVE validates corrected UBL and the resulting test sending copy while retaining the original findings",async()=>
        {
            await Validate(factory,id);
            Assert((await client.GetFromJsonAsync<DocumentDetail>(detailPath,ApiClient.Json)) is {ValidationPending:false,CanRepairXml:false});
            using var scope=factory.Services.CreateScope();
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            var archive=scope.ServiceProvider.GetRequiredService<Archive>();
            var document=(await db.Documents.FindAsync(id))!;
            Assert(document.State==DocumentState.Ready,document.Validation);
            var reports=JsonSerializer.Deserialize<RuleReport[]>(document.Validation)!;
            Assert(reports.Select(report=>report.Source).SequenceEqual(new[]{"Original","Corrected","Transmission"}));
            var rules=new[]{"UBL-CR-678","UBL-CR-679"};
            Assert(rules.All(rule=>reports[0].Issues.Any(issue=>issue.Code==rule)),document.Validation);
            Assert(reports.Skip(1).All(report=>report.Valid&&!report.Issues.Any(issue=>rules.Contains(issue.Code))));
            var sending=Ubl.Parse(await archive.Read(await archive.Of(id,"Transmission")));
            Assert(SellerRegistration(sending).Value=="B00042"&&!CategoryIds(sending).Attributes("schemeID").Any());
            Assert(sending.Root!.Element(Cac+"AccountingCustomerParty")!.Element(Cac+"Party")!.Element(Cbc+"EndpointID")!.Value=="LU00000101");
            Assert(factory.Services.GetRequiredService<FakeNetwork>().Requests.Count==0);
        });
    }

    private static async Task Validate(TestFactory factory,Guid id)
    {
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<Database>();
        var job=await db.Jobs.SingleAsync(job=>job.ReferenceId==id&&job.Kind=="Validate"&&job.State=="Ready");
        await scope.ServiceProvider.GetRequiredService<Processing>().Run(job);
    }

    private static byte[] Fixture()
    {
        var doc=Ubl.Parse(File.ReadAllBytes("samples/TEST-Invoice.xml"));
        var root=doc.Root!;
        root.Element(Cbc+"ID")!.Value="TEST-XML-CORRECTIONS";
        var legal=root.Element(Cac+"AccountingSupplierParty")!.Element(Cac+"Party")!.Element(Cac+"PartyLegalEntity")!;
        legal.Element(Cbc+"RegistrationName")!.Value="Example Supplier";
        legal.Add(new XElement(Cbc+"CompanyID","LU00000101"));
        var line=root.Element(Cac+"InvoiceLine")!;
        for(var i=1;i<=3;i++)
        {
            var part=i==1?line:new XElement(line);
            part.Element(Cbc+"ID")!.Value=i.ToString();
            var amount=i==3?"40.00":"30.00";
            part.Element(Cbc+"LineExtensionAmount")!.Value=amount;
            part.Element(Cac+"Price")!.Element(Cbc+"PriceAmount")!.Value=amount;
            if(i!=1)root.Add(part);
        }
        foreach(var category in CategoryIds(doc))category.SetAttributeValue("schemeID","UNCL5305");
        return Bytes(doc);
    }

    private static XElement SellerRegistration(XDocument doc)=>doc.Root!.Element(Cac+"AccountingSupplierParty")!.Element(Cac+"Party")!.Element(Cac+"PartyLegalEntity")!.Element(Cbc+"CompanyID")!;
    private static IEnumerable<XElement> CategoryIds(XDocument doc)=>doc.Descendants().Where(x=>x.Name==Cac+"TaxCategory"||x.Name==Cac+"ClassifiedTaxCategory").Elements(Cbc+"ID");
    private static byte[] Bytes(XDocument doc)=>Encoding.UTF8.GetBytes(doc.ToString(SaveOptions.DisableFormatting));
    private static void Assert(bool condition,string message="XML correction check failed."){if(!condition)throw new InvalidOperationException(message);}
}
