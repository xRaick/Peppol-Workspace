using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
namespace Peppol.Core;

public static class Ubl
{
    public static string RequireTestIdentifier(string? identifier)
    {
        if (identifier is null || !System.Text.RegularExpressions.Regex.IsMatch(identifier, @"\A[0-9]{4}:[a-zA-Z0-9._~-]{1,130}\z"))
            throw new InvalidOperationException("Set Safety:TestIdentifier to your registered test participant on the server and worker.");
        return identifier;
    }
    public static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
    public static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    public static XDocument Parse(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 52_428_800 });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }
    public static XElement Root(XDocument xml) => xml.Root is { } root && root.Name.LocalName is "Invoice" or "CreditNote" ? root : xml.Descendants().FirstOrDefault(x => x.Name.LocalName is "Invoice" or "CreditNote") ?? throw new InvalidDataException("Only UBL invoices and credit notes are supported.");
    public static void Read(byte[] bytes, StoredDocument d)
    {
        var root = Root(Parse(bytes));
        var expected = $"urn:oasis:names:specification:ubl:schema:xsd:{root.Name.LocalName}-2";
        if (root.Name.NamespaceName != expected) throw new InvalidDataException("The document is not UBL 2.1.");
        d.Kind=root.Name.LocalName; d.Number=Value(root,Cbc+"ID");
        var supplier=root.Element(Cac+"AccountingSupplierParty")?.Element(Cac+"Party");
        var customer=root.Element(Cac+"AccountingCustomerParty")?.Element(Cac+"Party");
        d.Sender=Identifier(supplier); d.Recipient=Identifier(customer);
        var party=d.Direction=="Outgoing"?customer:supplier;
        d.Party=party?.Element(Cac+"PartyLegalEntity")?.Element(Cbc+"RegistrationName")?.Value ?? party?.Element(Cac+"PartyName")?.Element(Cbc+"Name")?.Value ?? "";
        var payable=root.Element(Cac+"LegalMonetaryTotal")?.Element(Cbc+"PayableAmount");
        d.Amount=decimal.TryParse(payable?.Value,NumberStyles.Number,CultureInfo.InvariantCulture,out var amount)?amount:0;
        d.Currency=Value(root,Cbc+"DocumentCurrencyCode"); d.BuyerReference=Value(root,Cbc+"BuyerReference"); d.OrderReference=root.Element(Cac+"OrderReference")?.Element(Cbc+"ID")?.Value??"";
        d.DocumentType=$"urn:oasis:names:specification:ubl:schema:xsd:{d.Kind}-2::{d.Kind}##{Value(root,Cbc+"CustomizationID")}::2.1";
        d.Process=Value(root,Cbc+"ProfileID");
        d.Preview=$"{d.Kind} {d.Number}\n{d.Party}\n{d.Sender} → {d.Recipient}\n{d.Amount.ToString("N2",CultureInfo.InvariantCulture)} {d.Currency}\nBuyer reference: {d.BuyerReference}\nOrder: {d.OrderReference}\n\n"+string.Join("\n",root.Elements().Where(x=>x.Name.LocalName is "InvoiceLine" or "CreditNoteLine").Select(x=>$"{x.Element(Cac+"Item")?.Element(Cbc+"Name")?.Value} | {x.Element(Cbc+"LineExtensionAmount")?.Value} {d.Currency}"));
        if (string.IsNullOrWhiteSpace(d.Number)||string.IsNullOrWhiteSpace(d.Sender)||string.IsNullOrWhiteSpace(d.Recipient)) throw new InvalidDataException("Document number and supplier/customer Peppol identifiers are required.");
    }
    public static byte[] TestCopy(byte[] original, string companyName, string address, string city, string postalCode,
        string identifier, string countryCode, string vatNumber)
    {
        var target = RequireTestIdentifier(identifier);
        if (countryCode.Length != 2 || !countryCode.All(char.IsAsciiLetter))
            throw new InvalidOperationException("Set the two-letter company country code before validation.");
        var xml=Parse(original); var root=Root(xml);
        if(xml.Descendants().Any(x=>x.Name.LocalName=="Signature")) throw new InvalidDataException("Signed documents cannot be rewritten for testing. Export an unsigned test invoice.");
        if (Identifier(root.Element(Cac+"AccountingSupplierParty")?.Element(Cac+"Party")) != target)
            throw new InvalidDataException("The supplier must match the configured test participant.");
        var party=root.Element(Cac+"AccountingCustomerParty")?.Element(Cac+"Party")??throw new InvalidDataException("Customer party is missing.");
        Set(party,Cbc+"EndpointID",target[5..]).SetAttributeValue("schemeID",target[..4]);
        foreach(var id in party.Elements(Cac+"PartyIdentification").ToArray()) id.Remove();
        foreach(var name in party.Elements(Cac+"PartyName")) Set(name,Cbc+"Name",companyName);
        var legal=party.Element(Cac+"PartyLegalEntity");
        if(legal!=null){Set(legal,Cbc+"RegistrationName",companyName);legal.Elements(Cbc+"CompanyID").Remove();}
        foreach(var tax in party.Elements(Cac+"PartyTaxScheme").ToArray())
        {
            if (tax.Element(Cac+"TaxScheme")?.Element(Cbc+"ID")?.Value.Trim() != "VAT")
            {
                tax.Remove();
                continue;
            }
            if (string.IsNullOrWhiteSpace(vatNumber))
                throw new InvalidOperationException("Set Safety:TestVatNumber to replace the customer VAT number in test copies.");
            Set(tax,Cbc+"CompanyID",vatNumber);
        }
        var location=party.Element(Cac+"PostalAddress");
        if(location!=null){Set(location,Cbc+"StreetName",address);Set(location,Cbc+"CityName",city);Set(location,Cbc+"PostalZone",postalCode);var country=location.Element(Cac+"Country");if(country!=null)Set(country,Cbc+"IdentificationCode",countryCode.ToUpperInvariant());}
        party.Elements(Cac+"Contact").Remove();
        using var output=new MemoryStream(); using(var writer=XmlWriter.Create(output,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=false}))xml.Save(writer); return output.ToArray();
    }
    public static byte[] Extract(byte[] bytes) { var root=Root(Parse(bytes)); return Encoding.UTF8.GetBytes(new XDocument(new XElement(root)).ToString()); }
    private static string Identifier(XElement? party){var id=party?.Element(Cbc+"EndpointID");return id==null?"":$"{id.Attribute("schemeID")?.Value}:{id.Value}";}
    private static string Value(XElement x,XName n)=>x.Element(n)?.Value??"";
    private static XElement Set(XElement parent,XName name,string value){var item=parent.Element(name);if(item==null){item=new XElement(name);parent.AddFirst(item);}item.Value=value;return item;}
}
