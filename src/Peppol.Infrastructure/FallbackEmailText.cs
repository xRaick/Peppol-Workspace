using System.Globalization;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Infrastructure;

public static class FallbackEmailText
{
    public static (string Subject,string Body) Create(StoredDocument document,string language,string company,bool simulated)
    {
        if(language is not("de" or "fr" or "en"))throw new InvalidOperationException("Choose a supported email language.");
        var culture=CultureInfo.GetCultureInfo(language=="de"?"de-DE":language=="fr"?"fr-FR":"en-GB");
        var kind=language switch{"de"=>document.Kind=="CreditNote"?"Gutschrift":"Rechnung","fr"=>document.Kind=="CreditNote"?"Avoir":"Facture",_=>document.Kind=="CreditNote"?"Credit note":"Invoice"};
        var amount=document.Amount.ToString("N2",culture)+" "+document.Currency;
        var body=language switch
        {
            "de"=>$"Guten Tag,\n\nanbei erhalten Sie unser Dokument {document.Number} ({kind}) über {amount}.\n\nMit freundlichen Grüßen\n{company}",
            "fr"=>$"Bonjour,\n\nVeuillez trouver en pièce jointe notre document {document.Number} ({kind}) d’un montant de {amount}.\n\nCordialement,\n{company}",
            _=>$"Hello,\n\nPlease find attached our document {document.Number} ({kind}) for {amount}.\n\nKind regards,\n{company}"
        };
        if(simulated)body=(language switch
        {
            "de"=>"TEST-SIMULATION: Die Empfängerabwesenheit wurde lokal simuliert. Es gab keine Digiteal-Abfrage und keinen Peppol-Versand.",
            "fr"=>"SIMULATION TEST : l’absence du destinataire a été simulée localement. Aucune recherche Digiteal ni aucun envoi Peppol n’a été effectué.",
            _=>"TEST SIMULATION: recipient absence was simulated locally. No Digiteal lookup or Peppol transmission occurred."
        })+"\n\n"+body;
        return ((simulated?"[TEST SIMULATION] ":document.Environment==DeliveryEnvironment.Test?"[TEST] ":"")+kind+" "+document.Number,body);
    }
}
