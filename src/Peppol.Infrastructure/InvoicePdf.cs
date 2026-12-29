using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public static class InvoicePdf
{
    public const string Version="2";
    static InvoicePdf(){if(PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows!=true)PdfSharp.Fonts.GlobalFontSettings.UseWindowsFontsUnderWindows=true;}
    public static byte[] Render(byte[] xml,DeliveryEnvironment environment,string language="de")
    {
        var invoice=InvoiceReader.Read(xml);
        using var renderer=new Layout(invoice,environment,language);
        return renderer.Render();
    }
    private sealed class Layout:IDisposable
    {
        private readonly InvoicePreview invoice;private readonly DeliveryEnvironment environment;private readonly string language;private readonly CultureInfo culture;
        private readonly PdfDocument pdf=new();private XGraphics graphics=null!;private double y;
        private readonly XFont regular=new("Arial",9);private readonly XFont small=new("Arial",8);private readonly XFont bold=new("Arial",9,XFontStyleEx.Bold);private readonly XFont title=new("Arial",22,XFontStyleEx.Bold);
        private static readonly XColor Ink=XColor.FromArgb(25,36,58),Muted=XColor.FromArgb(82,98,122),Blue=XColor.FromArgb(40,92,228),Line=XColor.FromArgb(220,228,239),Pale=XColor.FromArgb(241,245,252);
        private const double Left=42,Width=511,Bottom=775;
        public Layout(InvoicePreview invoice,DeliveryEnvironment environment,string language){this.invoice=invoice;this.environment=environment;this.language=language is "fr" or "en"?language:"de";culture=CultureInfo.GetCultureInfo(this.language=="fr"?"fr-FR":this.language=="en"?"en-GB":"de-DE");pdf.Info.Title=invoice.Kind+" "+invoice.Number;pdf.Info.Subject="Readable rendering of archived UBL; original XML remains authoritative";pdf.Info.Creator="Peppol Workspace / UBL renderer v2";}
        private string T(string key)=>Labels.TryGetValue(key,out var values)?values[language=="de"?0:language=="fr"?1:2]:key;
        private string N(string value,bool money=true)=>decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number)?number.ToString(money?"N2":"0.####",culture):value;
        private string Date(string value)=>DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date.ToString("d",culture):value;
        private void Draw(string text,XFont font,double x,double top,XColor? color=null)=>graphics.DrawString(text,font,new XSolidBrush(color??Ink),new XRect(x,top,Width,18),XStringFormats.TopLeft);
        private List<string> Wrap(string text,XFont font,double width)
        {
            var result=new List<string>();
            foreach(var paragraph in text.Replace("\r","").Replace('\t',' ').Split('\n'))
            {
                if(paragraph.Length==0){result.Add("");continue;}
                var remaining=paragraph;
                while(remaining.Length>0)
                {
                    var low=1;var high=remaining.Length;var count=1;
                    while(low<=high){var mid=(low+high)/2;if(graphics.MeasureString(remaining[..mid],font).Width<=width){count=mid;low=mid+1;}else high=mid-1;}
                    if(count<remaining.Length){var space=remaining.LastIndexOf(' ',count-1,count);if(space>count/2)count=space;}
                    result.Add(remaining[..count]);remaining=remaining[count..].TrimStart();
                }
            }
            return result;
        }
        private void NewPage()
        {
            graphics?.Dispose();var page=pdf.AddPage();page.Size=PdfSharp.PageSize.A4;graphics=XGraphics.FromPdfPage(page);
            graphics.DrawRectangle(new XSolidBrush(Blue),Left,33,34,4);Draw(T(invoice.Kind),title,Left,48);
            var number=Wrap(invoice.Number,bold,Width-180);var top=50d;foreach(var line in number.Take(3)){Draw(line,bold,Left+180,top);top+=12;}
            var headerBottom=Math.Max(88,top+5);if(environment==DeliveryEnvironment.Test)Draw("TEST - "+T("Test"),small,Left,headerBottom-13,XColor.FromArgb(128,80,0));
            graphics.DrawLine(new XPen(Line,1),Left,headerBottom,Left+Width,headerBottom);y=headerBottom+17;
        }
        private bool Ensure(double height){if(y+height<=Bottom)return false;NewPage();return true;}
        private void Heading(string key){Ensure(34);y+=8;Draw(T(key),bold,Left,y,Blue);y+=21;}
        private void Paragraph(string value,XFont? font=null)
        {font??=regular;foreach(var line in Wrap(value,font,Width)){Ensure(14);Draw(line,font,Left,y);y+=13;}}
        private void Field(string label,string value,bool emphasize=false)
        {
            var labels=Wrap(T(label),emphasize?bold:small,220);var values=Wrap(value,emphasize?bold:regular,265);var count=Math.Max(labels.Count,values.Count);
            for(var i=0;i<count;i++){Ensure(16);if(emphasize)graphics.DrawRectangle(new XSolidBrush(Pale),Left,y-3,Width,20);if(i<labels.Count)Draw(labels[i],emphasize?bold:small,Left+8,y,emphasize?Ink:Muted);if(i<values.Count){var width=graphics.MeasureString(values[i],emphasize?bold:regular).Width;Draw(values[i],emphasize?bold:regular,Left+Width-8-width,y);}y+=17;}
        }
        private void Parties()
        {
            var supplier=invoice.Supplier;var customer=invoice.Customer;
            List<string> Lines(InvoiceParty party){var text=string.Join("\n",new[]{party.Name,party.Address,party.Vat.Length>0?T("VatNumber")+": "+party.Vat:"",party.Identifier.Length>0?"Peppol: "+party.Identifier:"",party.Contact}.Where(x=>x.Length>0));return Wrap(text,bold,240);}
            var left=Lines(supplier);var right=Lines(customer);Draw(T("Supplier"),small,Left,y,Muted);Draw(T("Customer"),small,Left+270,y,Muted);y+=17;
            for(var i=0;i<Math.Max(left.Count,right.Count);i++){Ensure(14);if(i<left.Count)Draw(left[i],i==0?bold:regular,Left,y);if(i<right.Count)Draw(right[i],i==0?bold:regular,Left+270,y);y+=13;}
            y+=15;
        }
        private readonly double[] columns=[42,75,310,356,394,461,513,553];
        private void TableHeader()
        {
            Ensure(31);graphics.DrawRectangle(new XSolidBrush(Pale),Left,y-4,Width,25);
            var keys=new[]{"Position","Description","Quantity","Unit","Price","Net","VAT"};for(var i=0;i<7;i++)Draw(T(keys[i]),small,columns[i]+4,y+2,Muted);y+=29;
        }
        private void Lines()
        {
            Heading("Lines");TableHeader();
            foreach(var line in invoice.Lines)
            {
                var description=line.Description;if(line.PriceBaseQuantity.Length>0)description+="\n"+T("PriceBasis")+": "+N(line.PriceBaseQuantity,false)+" "+line.PriceBaseUnit;
                var values=new[]{line.Number,description,N(line.Quantity,false),line.Unit,N(line.Price),N(line.Net),N(line.VatRate,false)+(line.VatRate.Length>0?"%":"")};
                var cells=values.Select((value,i)=>Wrap(value,regular,columns[i+1]-columns[i]-8)).ToArray();var count=cells.Max(x=>x.Count);
                var rowHeight=count*13+16;if(rowHeight<Bottom-150&&y+rowHeight>Bottom){NewPage();TableHeader();}
                for(var row=0;row<count;row++)
                {
                    if(Ensure(16))TableHeader();
                    for(var col=0;col<7;col++)if(row<cells[col].Count){var text=cells[col][row];var x=columns[col]+4;if(col is 2 or 4 or 5 or 6)x=columns[col+1]-4-graphics.MeasureString(text,regular).Width;Draw(text,regular,x,y);}
                    y+=13;
                }
                y+=7;graphics.DrawLine(new XPen(Line,.5),Left,y,Left+Width,y);y+=9;
            }
        }
        public byte[] Render()
        {
            NewPage();Parties();Field("InvoiceNumber",invoice.Number);Field("IssueDate",Date(invoice.IssueDate));if(invoice.DueDate.Length>0)Field("DueDate",Date(invoice.DueDate));Field("Currency",invoice.Currency);
            foreach(var reference in invoice.References)Field(reference.Label,reference.Value);
            Lines();Ensure(Math.Min(invoice.Totals.Count*17+34,Bottom-130));Heading("Totals");
            foreach(var total in invoice.Totals)
            {
                var value=total.Label is "TaxBreakdown"?TaxBreakdown(total.Value):total.Label=="TaxAmount"?MoneyWithCurrency(total.Value):N(total.Value)+" "+invoice.Currency;
                Field(total.Label,value,total.Label=="PayableAmount");
            }
            if(invoice.Payment.Count>0){Heading("Payment");foreach(var payment in invoice.Payment)Field(payment.Label,payment.Value);}
            if(invoice.Notes.Count>0){Heading("Notes");foreach(var note in invoice.Notes){Paragraph(note);y+=6;}}
            graphics.Dispose();graphics=null!;
            for(var i=0;i<pdf.PageCount;i++)using(var footer=XGraphics.FromPdfPage(pdf.Pages[i],XGraphicsPdfPageOptions.Append))
            {
                footer.DrawLine(new XPen(Line,.6),Left,795,Left+Width,795);footer.DrawString(T("Rendering"),small,new XSolidBrush(Muted),new XRect(Left,803,Width-55,12),XStringFormats.TopLeft);footer.DrawString($"{i+1} / {pdf.PageCount}",small,new XSolidBrush(Muted),new XRect(Left,803,Width,12),XStringFormats.TopRight);
            }
            using var output=new MemoryStream();pdf.Save(output,false);return output.ToArray();
        }
        private string MoneyWithCurrency(string value){var parts=value.Split(' ',StringSplitOptions.RemoveEmptyEntries);return parts.Length==2?N(parts[0])+" "+parts[1]:value;}
        private string TaxBreakdown(string value){var parts=value.Split(['·','→'],StringSplitOptions.TrimEntries);return parts.Length==4?parts[0]+" / "+N(parts[1].TrimEnd('%'),false)+"% / "+N(parts[2])+" -> "+N(parts[3])+" "+invoice.Currency:value.Replace("→","->").Replace("·","/");}
        public void Dispose(){graphics?.Dispose();pdf.Dispose();}
    }
    private static readonly Dictionary<string,string[]> Labels=new()
    {
        ["Invoice"]=["RECHNUNG","FACTURE","INVOICE"],["CreditNote"]=["GUTSCHRIFT","NOTE DE CREDIT","CREDIT NOTE"],["InvoiceNumber"]=["Rechnungsnummer","Numéro de document","Document number"],["Test"]=["Keine Zahlungsaufforderung","Ne pas payer","Not a payment request"],
        ["Supplier"]=["RECHNUNGSSTELLER","FOURNISSEUR","SUPPLIER"],["Customer"]=["RECHNUNGSEMPFÄNGER","CLIENT","CUSTOMER"],["IssueDate"]=["Rechnungsdatum","Date de facture","Invoice date"],["DueDate"]=["Fällig am","Echéance","Due date"],["Currency"]=["Währung","Devise","Currency"],
        ["VatNumber"]=["USt-IdNr.","N° TVA","VAT number"],
        ["BuyerReference"]=["Käuferreferenz","Référence acheteur","Buyer reference"],["OrderReference"]=["Bestellreferenz","Commande","Purchase order"],["BillingReference"]=["Vorherige Rechnung","Facture précédente","Previous invoice"],["ContractDocumentReference"]=["Vertrag","Contrat","Contract"],["DespatchDocumentReference"]=["Lieferschein","Expédition","Despatch reference"],["ReceiptDocumentReference"]=["Wareneingangsreferenz","Réception","Receipt reference"],["ProjectReference"]=["Projekt","Projet","Project"],
        ["Lines"]=["Rechnungspositionen","Lignes de facture","Line items"],["PriceBasis"]=["Preisbezugsmenge","Quantité de base du prix","Price base quantity"],["Position"]=["Pos.","N°","No."],["Description"]=["Beschreibung","Description","Description"],["Quantity"]=["Menge","Qté","Qty"],["Unit"]=["Einh.","Unité","Unit"],["Price"]=["Preis","Prix","Price"],["Net"]=["Netto","HT","Net"],["VAT"]=["MwSt.","TVA","VAT"],
        ["Totals"]=["Beträge","Totaux","Totals"],["LineExtensionAmount"]=["Positionssumme","Total des lignes","Line subtotal"],["AllowanceTotalAmount"]=["Nachlässe","Remises","Discounts"],["ChargeTotalAmount"]=["Zuschläge","Frais","Charges"],["TaxExclusiveAmount"]=["Summe netto","Total HT","Total excl. VAT"],["TaxAmount"]=["Mehrwertsteuer","Montant TVA","VAT amount"],["TaxBreakdown"]=["Steueraufteilung","Ventilation TVA","VAT breakdown"],["TaxInclusiveAmount"]=["Summe brutto","Total TTC","Total incl. VAT"],["PrepaidAmount"]=["Bereits bezahlt","Déjà payé","Already paid"],["PayableRoundingAmount"]=["Rundung","Arrondi","Rounding"],["PayableAmount"]=["Zahlbetrag","Montant à payer","Amount due"],
        ["Payment"]=["Zahlungsdaten","Paiement","Payment details"],["PaymentMeansCode"]=["Zahlungsart-Code","Code moyen de paiement","Payment method code"],["PaymentID"]=["Zahlungsreferenz","Référence de paiement","Payment reference"],["Account"]=["Konto / IBAN","Compte / IBAN","Account / IBAN"],["AccountName"]=["Kontoinhaber","Titulaire","Account holder"],["Bank"]=["Bank / BIC","Banque / BIC","Bank / BIC"],["PaymentTerms"]=["Zahlungsbedingungen","Conditions de paiement","Payment terms"],["Notes"]=["Hinweise","Notes","Notes"],
        ["Rendering"]=["UBL-Darstellung - Original-XML bleibt das elektronische Dokument.","Rendu UBL - le XML original reste le document électronique.","UBL rendering - original XML remains the electronic document."]
    };
}
