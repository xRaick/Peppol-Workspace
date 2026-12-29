using System.Xml.Linq;
using Peppol.Contracts;
namespace Peppol.Core;

public static class InvoiceReader
{
    public static InvoicePreview Read(byte[] bytes)
    {
        var root=Ubl.Root(Ubl.Parse(bytes));
        if(root.Name.NamespaceName!=$"urn:oasis:names:specification:ubl:schema:xsd:{root.Name.LocalName}-2")throw new InvalidDataException("Unsupported invoice namespace.");
        string V(XElement? parent,string name)=>parent?.Element(Ubl.Cbc+name)?.Value??"";
        string Reference(string name)=>V(root.Element(Ubl.Cac+name),"ID");
        InvoiceParty Party(string name)
        {
            var party=root.Element(Ubl.Cac+name)?.Element(Ubl.Cac+"Party");
            var endpoint=party?.Element(Ubl.Cbc+"EndpointID");
            var address=party?.Element(Ubl.Cac+"PostalAddress");
            var contact=party?.Element(Ubl.Cac+"Contact");
            var lines=new[]{V(address,"StreetName"),V(address,"AdditionalStreetName"),string.Join(" ",new[]{V(address,"PostalZone"),V(address,"CityName")}.Where(x=>x.Length>0)),V(address?.Element(Ubl.Cac+"Country"),"IdentificationCode")};
            return new(V(party?.Element(Ubl.Cac+"PartyLegalEntity"),"RegistrationName") is {Length:>0} legal?legal:V(party?.Element(Ubl.Cac+"PartyName"),"Name"),endpoint==null?"":endpoint.Attribute("schemeID")?.Value+":"+endpoint.Value,string.Join(", ",party?.Elements(Ubl.Cac+"PartyTaxScheme").Select(x=>V(x,"CompanyID"))??[]),string.Join("\n",lines.Where(x=>x.Length>0)),string.Join(" · ",new[]{V(contact,"Name"),V(contact,"ElectronicMail"),V(contact,"Telephone")}.Where(x=>x.Length>0)),V(contact,"ElectronicMail"));
        }
        var references=new List<InvoiceField>();
        void Field(List<InvoiceField> list,string name,string value){if(!string.IsNullOrWhiteSpace(value))list.Add(new(name,value));}
        Field(references,"BuyerReference",V(root,"BuyerReference"));
        foreach(var name in new[]{"OrderReference","ContractDocumentReference","DespatchDocumentReference","ReceiptDocumentReference","ProjectReference"})Field(references,name,Reference(name));
        foreach(var reference in root.Elements(Ubl.Cac+"BillingReference"))Field(references,"BillingReference",V(reference.Element(Ubl.Cac+"InvoiceDocumentReference"),"ID"));
        var lines=root.Elements().Where(x=>x.Name==Ubl.Cac+"InvoiceLine"||x.Name==Ubl.Cac+"CreditNoteLine").Select(line=>
        {
            var item=line.Element(Ubl.Cac+"Item");var quantity=line.Element(Ubl.Cbc+"InvoicedQuantity")??line.Element(Ubl.Cbc+"CreditedQuantity");
            var description=string.Join("\n",new[]{V(item,"Name"),V(item,"Description")}.Where(x=>x.Length>0).Distinct());
            var basis=line.Element(Ubl.Cac+"Price")?.Element(Ubl.Cbc+"BaseQuantity");
            return new InvoiceLine(V(line,"ID"),description,quantity?.Value??"",quantity?.Attribute("unitCode")?.Value??"",V(line.Element(Ubl.Cac+"Price"),"PriceAmount"),V(line,"LineExtensionAmount"),V(item?.Element(Ubl.Cac+"ClassifiedTaxCategory"),"Percent"),basis?.Value??"",basis?.Attribute("unitCode")?.Value??"");
        }).ToArray();
        var totals=new List<InvoiceField>();var monetary=root.Element(Ubl.Cac+"LegalMonetaryTotal");
        foreach(var name in new[]{"LineExtensionAmount","AllowanceTotalAmount","ChargeTotalAmount","TaxExclusiveAmount"})Field(totals,name,V(monetary,name));
        foreach(var tax in root.Elements(Ubl.Cac+"TaxTotal"))
        {
            var taxAmount=tax.Element(Ubl.Cbc+"TaxAmount");
            Field(totals,"TaxAmount",taxAmount?.Value+" "+taxAmount?.Attribute("currencyID")?.Value);
            foreach(var subtotal in tax.Elements(Ubl.Cac+"TaxSubtotal"))Field(totals,"TaxBreakdown",V(subtotal.Element(Ubl.Cac+"TaxCategory"),"ID")+" · "+V(subtotal.Element(Ubl.Cac+"TaxCategory"),"Percent")+"% · "+V(subtotal,"TaxableAmount")+" → "+V(subtotal,"TaxAmount"));
        }
        foreach(var name in new[]{"TaxInclusiveAmount","PrepaidAmount","PayableRoundingAmount","PayableAmount"})Field(totals,name,V(monetary,name));
        var payment=new List<InvoiceField>();
        foreach(var means in root.Elements(Ubl.Cac+"PaymentMeans"))
        {
            Field(payment,"PaymentMeansCode",V(means,"PaymentMeansCode"));Field(payment,"PaymentID",V(means,"PaymentID"));
            var account=means.Element(Ubl.Cac+"PayeeFinancialAccount");Field(payment,"Account",V(account,"ID"));Field(payment,"AccountName",V(account,"Name"));Field(payment,"Bank",V(account?.Element(Ubl.Cac+"FinancialInstitutionBranch"),"ID"));
        }
        foreach(var terms in root.Elements(Ubl.Cac+"PaymentTerms"))Field(payment,"PaymentTerms",V(terms,"Note"));
        return new(V(root,"ID"),root.Name.LocalName,V(root,"IssueDate"),V(root,"DueDate"),V(root,"DocumentCurrencyCode"),Party("AccountingSupplierParty"),Party("AccountingCustomerParty"),references,lines,totals,payment,root.Elements(Ubl.Cbc+"Note").Select(x=>x.Value).ToArray());
    }
}
