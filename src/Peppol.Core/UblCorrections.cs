using System.Text;
using System.Xml;
using System.Xml.Linq;
using Peppol.Contracts;

namespace Peppol.Core;

public sealed record UblCorrectionPlan(byte[]? Xml,IReadOnlyList<XmlCorrectionChange> Changes,string Notice="");
public sealed record RegistrationProfile(string Identifier, string SupplierName, string RegistrationNumber);

public static class UblCorrections
{
    private const string BillingId = "urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0";
    private const string UblNamespace = "urn:oasis:names:specification:ubl:schema:xsd:";
    private static readonly XNamespace Cac = Ubl.Cac;
    private static readonly XNamespace Cbc = Ubl.Cbc;

    public static UblCorrectionPlan Propose(byte[] source, RegistrationProfile? profile = null)
    {
        var xml = Ubl.Parse(source);
        var root = xml.Root;
        if (root == null || root.Name != XName.Get("Invoice",UblNamespace+"Invoice-2") &&
                           root.Name != XName.Get("CreditNote",UblNamespace+"CreditNote-2") ||
                           One(root.Elements(Cbc+"CustomizationID"))?.Value.Trim() != BillingId)
            return new(null,[],"XmlRepairUnsupported");

        if (root.Descendants().Any(element=>element.Name.LocalName=="Signature"))
            return new(null,[],"XmlRepairSigned");

        var changes = new List<XmlCorrectionChange>();
        var notice = RepairRegistration(root,changes,profile);
        RemoveCategorySchemes(root,Cac+"TaxCategory","UBL-CR-678","XmlRepairDocumentTax",changes);
        RemoveCategorySchemes(root,Cac+"ClassifiedTaxCategory","UBL-CR-679","XmlRepairItemTax",changes);
        if (changes.Count==0) return new(null,changes,notice);

        using var output = new MemoryStream();
        using (var writer=XmlWriter.Create(output,new XmlWriterSettings{Encoding=new UTF8Encoding(false)}))
            xml.Save(writer);
        return new(output.ToArray(),changes,notice);
    }

    private static string RepairRegistration(XElement root,List<XmlCorrectionChange> changes,RegistrationProfile? profile)
    {
        // The optional RCS mapping applies only to a matching Luxembourg VAT participant.
        if (profile == null || string.IsNullOrWhiteSpace(profile.SupplierName) ||
            !System.Text.RegularExpressions.Regex.IsMatch(profile.Identifier, @"\A9938:LU[0-9]{8}\z") ||
            !System.Text.RegularExpressions.Regex.IsMatch(profile.RegistrationNumber, @"\A[A-Z][0-9]{1,10}\z"))
            return "";
        var vatNumber = profile.Identifier[5..];
        var supplier = One(root.Elements(Cac+"AccountingSupplierParty"));
        var party = supplier==null?null:One(supplier.Elements(Cac+"Party"));
        if (party==null) return "";

        var endpoint = One(party.Elements(Cbc+"EndpointID"));
        var vatScheme = One(party.Elements(Cac+"PartyTaxScheme").Where(tax=>
            One(tax.Elements(Cac+"TaxScheme"))?.Element(Cbc+"ID")?.Value.Trim()=="VAT"));
        var address = One(party.Elements(Cac+"PostalAddress"));
        var country = address==null?null:One(address.Elements(Cac+"Country"));
        if (endpoint?.Value.Trim()!=vatNumber || (string?)endpoint.Attribute("schemeID")!="9938" || vatScheme==null ||
            One(vatScheme.Elements(Cbc+"CompanyID"))?.Value.Trim()!=vatNumber || country==null ||
            One(country.Elements(Cbc+"IdentificationCode"))?.Value.Trim()!="LU")
            return "";

        var entities = party.Elements(Cac+"PartyLegalEntity").ToArray();
        if (entities.Length>1) return "XmlRepairRegistrationReview";
        var entity = entities.SingleOrDefault();
        var names = entity?.Elements(Cbc+"RegistrationName") ?? party.Elements(Cac+"PartyName").Elements(Cbc+"Name");
        var name = One(names);
        if (name == null || name.Value.Trim()!=profile.SupplierName) return "XmlRepairRegistrationReview";

        var identifiers = entity?.Elements(Cbc+"CompanyID").ToArray() ?? [];
        if (identifiers.Length>1) return "XmlRepairRegistrationReview";
        var id = identifiers.SingleOrDefault();
        var before = id?.Value.Trim() ?? "";
        if (before==profile.RegistrationNumber) return "";
        if ((before.Length>0 && before!=vatNumber) || id?.HasElements==true) return "XmlRepairRegistrationReview";

        var beforeXml = Snippet(id);
        if (entity==null)
        {
            entity = new XElement(Cac+"PartyLegalEntity",new XElement(Cbc+"RegistrationName",profile.SupplierName));
            party.Elements(Cac+"PartyTaxScheme").Last().AddAfterSelf(entity);
            name = entity.Element(Cbc+"RegistrationName")!;
        }
        if (id==null)
        {
            id = new XElement(Cbc+"CompanyID");
            name.AddAfterSelf(id);
        }
        id.Attribute("schemeID")?.Remove();
        id.Value = profile.RegistrationNumber;
        changes.Add(new("LU-RCS-001","XmlRepairRegistration",before,id.Value,beforeXml,Snippet(id)));
        return "";
    }

    private static void RemoveCategorySchemes(XElement root,XName category,string rule,string field,List<XmlCorrectionChange> changes)
    {
        foreach (var id in root.Descendants(category).Elements(Cbc+"ID"))
        {
            if (id.Attribute("schemeID") is not { } scheme) continue;
            var beforeXml = Snippet(id);
            scheme.Remove();
            changes.Add(new(rule,field,scheme.Value,"",beforeXml,Snippet(id)));
        }
    }

    private static XElement? One(IEnumerable<XElement> nodes)
    {
        var found = nodes.Take(2).ToArray();
        return found.Length==1?found[0]:null;
    }

    private static string Snippet(XElement? element) => element?.ToString(SaveOptions.DisableFormatting) ?? "";
}
