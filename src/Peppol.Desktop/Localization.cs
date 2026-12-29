using System.Windows;
using Peppol.Contracts;
namespace Peppol.Desktop;
public static class L
{
    public static string Language {get;private set;}="de";
    // Each row is key | English | French | German. Technical provider evidence is retained verbatim.
    private const string Rows="""
XmlRepairServerUpdate|This server does not support XML corrections. Install the coordinated Server and Worker update, then reopen the document.|Ce serveur ne prend pas en charge les corrections XML. Installez la mise à jour coordonnée du serveur et du service, puis rouvrez le document.|Der Server unterstützt XML-Korrekturen noch nicht. Installieren Sie das gemeinsame Server- und Worker-Update und öffnen Sie den Beleg erneut.
XmlRepairWaitValidation|Wait for validation to finish, then reopen the correction review.|Attendez la fin de la validation, puis rouvrez la vérification des corrections.|Warten Sie auf das Ende der Validierung und öffnen Sie die Korrekturprüfung erneut.
XmlRepairAlreadyApplied|Corrections were already approved for this document. The Validation tab shows the result.|Les corrections de ce document ont déjà été approuvées. Le résultat figure dans l’onglet Validation.|Für diesen Beleg wurden bereits Korrekturen übernommen. Das Ergebnis steht unter Validierung.
ConnectedServerVersion|Connected server version|Version du serveur connecté|Version des verbundenen Servers
UnknownServerVersion|Version unavailable|Version indisponible|Version nicht verfügbar
PartnerInvoiceEmail|Invoice email address|Adresse e-mail de facturation|Rechnungs-E-Mail-Adresse
SavePartnerSettings|Save partner settings|Enregistrer les paramètres du partenaire|Partnereinstellungen speichern
SavePartnerInvoiceEmail|Save invoice email address|Enregistrer l’adresse e-mail de facturation|Rechnungs-E-Mail-Adresse speichern
PartnerInvoiceEmailServerUpdate|Saving invoice email addresses requires the Peppol 1.3.18 server update.|L’enregistrement des adresses e-mail de facturation nécessite la mise à jour 1.3.18 du serveur Peppol.|Zum Speichern von Rechnungs-E-Mail-Adressen ist das Peppol-Serverupdate 1.3.18 erforderlich.
PartnerInvoiceEmailRefresh|Refresh the partner record before saving the invoice email address.|Actualisez la fiche partenaire avant d’enregistrer l’adresse e-mail de facturation.|Aktualisieren Sie den Geschäftspartner, bevor Sie die Rechnungs-E-Mail-Adresse speichern.
InvalidPartnerInvoiceEmail|Enter a single invoice email address, or leave the field blank to clear it.|Saisissez une seule adresse e-mail de facturation, ou laissez le champ vide pour la supprimer.|Geben Sie eine einzelne Rechnungs-E-Mail-Adresse ein. Zum Entfernen lassen Sie das Feld leer.
PartnerInvoiceEmailResult|Saved invoice email address: {0}|Adresse e-mail de facturation enregistrée : {0}|Hinterlegte Rechnungs-E-Mail-Adresse: {0}
PartnerInvoiceEmailMissing|No invoice email address is saved for this recipient. You can add it in the partner record.|Aucune adresse e-mail de facturation n’est enregistrée pour ce destinataire. Vous pouvez l’ajouter dans la fiche partenaire.|Für diesen Empfänger ist keine Rechnungs-E-Mail-Adresse hinterlegt. Sie können sie beim Geschäftspartner hinterlegen.
PartnerInvoiceEmailTestNote|Email delivery in Test uses the configured test mailbox.|En mode Test, l’envoi utilise la boîte e-mail de test configurée.|Im Testmodus nutzt der E-Mail-Versand das konfigurierte Testpostfach.
PartnerInvoiceEmailReviewHint|Review the saved invoice email address before approving delivery.|Vérifiez l’adresse e-mail de facturation enregistrée avant de confirmer l’envoi.|Prüfen Sie die hinterlegte Rechnungs-E-Mail-Adresse vor der Versandfreigabe.
PartnerInvoiceEmailChanged|The partner’s invoice email address changed while this draft was open. Reopen the email review to use the current address.|L’adresse e-mail de facturation du partenaire a changé. Rouvrez l’aperçu de l’e-mail pour utiliser l’adresse actuelle.|Die Rechnungs-E-Mail-Adresse des Partners hat sich geändert. Öffnen Sie die E-Mail-Prüfung erneut, um die aktuelle Adresse zu verwenden.
ReviewXmlCorrections|Review XML corrections|Vérifier les corrections XML|XML-Korrekturen prüfen
XmlRepairOne|1 proposed correction|1 correction proposée|1 Korrektur vorgeschlagen
XmlRepairMany|{0} proposed corrections|{0} corrections proposées|{0} Korrekturen vorgeschlagen
XmlRepairRecommendation|Validation found changes the app can make for you. Review them before applying them.|La validation a détecté des corrections que l’application peut effectuer. Vérifiez-les avant de les appliquer.|Die Prüfung hat Angaben gefunden, die die App für Sie korrigieren kann. Prüfen Sie die Vorschläge vor der Übernahme.
XmlRepairLater|Review later|Vérifier plus tard|Später prüfen
XmlRepairRegistration|Commercial registration number|Numéro RCS|Handelsregisternummer
XmlRepairDocumentTax|Document tax information|Données fiscales du document|Steuerangaben zum Beleg
XmlRepairItemTax|Item tax information|Données fiscales des articles|Steuerangaben zu Artikeln
XmlRepairReplaceNumber|Change from {0} to {1}.|Remplacer {0} par {1}.|Von {0} auf {1} ändern.
XmlRepairInsertNumber|Set the number to {0}.|Renseigner le numéro {0}.|{0} eintragen.
XmlRepairCleanOne|Remove an unnecessary label added by the export.|Retirer une mention superflue ajoutée à l’export.|Eine überflüssige Kennzeichnung aus dem Export entfernen.
XmlRepairCleanMany|Remove unnecessary labels added by the export.|Retirer les mentions superflues ajoutées à l’export.|Überflüssige Kennzeichnungen aus dem Export entfernen.
XmlRepairRegistrationReview|Review the seller’s registration number in the ERP system.|Vérifiez le numéro RCS du vendeur dans votre ERP.|Die Handelsregisternummer des Verkäufers bitte im ERP-System prüfen.
XmlRepairBefore|Before|Avant|Vorher
XmlRepairAfter|After|Après|Nachher
XmlRepairRecheck|After approval, the app validates the corrected copy. Sending requires a separate approval.|Après confirmation, l’application valide la copie corrigée. L’envoi nécessite une confirmation distincte.|Nach der Freigabe prüft die Anwendung die korrigierte Kopie. Der Versand erfordert eine separate Freigabe.
XmlRepairApply|Apply correction|Appliquer la correction|Korrektur übernehmen
XmlRepairApplyMany|Apply all {0} corrections|Appliquer les {0} corrections|Alle {0} Korrekturen übernehmen
XmlRepairUnavailable|Corrections are available for outgoing drafts after validation and before a delivery attempt. Refresh the document to check its current status.|Les corrections sont disponibles pour les brouillons sortants après validation et avant une tentative d’envoi. Actualisez le document pour consulter son statut.|Korrekturen sind für Ausgangsentwürfe nach der Prüfung und vor einem Versandversuch verfügbar. Aktualisieren Sie den Beleg, um den Status zu prüfen.
XmlRepairChanged|The correction proposal has changed. Open the review again.|La proposition de correction a changé. Ouvrez à nouveau l’aperçu.|Der Korrekturvorschlag hat sich geändert. Öffnen Sie die Prüfung erneut.
XmlRepairNone|There are no automatic corrections for this document.|Aucune correction automatique n’est proposée pour ce document.|Für diesen Beleg gibt es keine automatischen Korrekturen.
XmlRepairSigned|This document is signed. Correct it in the ERP system and export it again.|Ce document est signé. Corrigez-le dans votre ERP, puis exportez-le à nouveau.|Dieser Beleg ist signiert. Korrigieren Sie ihn im ERP-System und exportieren Sie ihn erneut.
XmlRepairUnsupported|Automatic corrections are available for Peppol UBL invoices and credit notes.|Les corrections automatiques sont disponibles pour les factures et avoirs UBL Peppol.|Automatische Korrekturen sind für Peppol-UBL-Rechnungen und -Gutschriften verfügbar.
XmlRepairValidationIntro|Use Review XML corrections to check for repair suggestions. Correct any other invoice data in the ERP system.|Ouvrez Vérifier les corrections XML pour voir les suggestions. Corrigez les autres données de facturation dans votre ERP.|Wählen Sie XML-Korrekturen prüfen, um Korrekturvorschläge zu sehen. Weitere Rechnungsdaten korrigieren Sie im ERP-System.
XmlRepairValidationQueued|Corrections approved. The corrected copy is queued for validation.|Corrections approuvées. La copie corrigée est en attente de validation.|Korrekturen übernommen. Die korrigierte Kopie wartet auf die Validierung.
ValidationCorrected|Corrected XML|XML corrigé|Korrigierte XML
DownloadCorrectedXml|Save corrected XML|Enregistrer le XML corrigé|Korrigierte XML speichern
DownloadCorrectedXmlHint|Download the XML after approved corrections.|Télécharger le XML après les corrections approuvées.|XML mit den freigegebenen Korrekturen herunterladen.
History.XML corrections approved|XML corrections approved|Corrections XML approuvées|XML-Korrekturen freigegeben
EmailMissingPdfWarning|No PDF attached. Attach your ERP PDF, or explicitly confirm sending the XML only.|Aucun PDF joint. Joignez le PDF de votre ERP ou confirmez explicitement l’envoi du XML seul.|Keine PDF angehängt. Fügen Sie Ihre ERP-PDF hinzu oder bestätigen Sie ausdrücklich den Versand nur mit XML.
EmailWithoutPdfConfirm|No PDF is attached. Do you really want to send this email with the XML document only?|Aucun PDF n’est joint. Voulez-vous vraiment envoyer cet e-mail avec uniquement le document XML ?|Es ist keine PDF angehängt. Möchten Sie diese E-Mail wirklich nur mit dem XML-Dokument senden?
EmailPdfConfirmationRequired|Confirm sending without a PDF in the email review first.|Confirmez d’abord l’envoi sans PDF dans l’aperçu de l’e-mail.|Bestätigen Sie zuerst in der E-Mail-Prüfung den Versand ohne PDF.
EmailReviewRequired|This queued email requires a new attachment review. Reopen email fallback and approve again.|Cet e-mail nécessite une nouvelle vérification des pièces jointes. Rouvrez l’envoi de remplacement et confirmez.|Diese vorgemerkte E-Mail erfordert eine neue Anhangprüfung. Öffnen Sie den E-Mail-Ersatzversand und bestätigen Sie erneut.
AttachPeppolPdf|Attach ERP PDF for Peppol|Joindre le PDF ERP pour Peppol|ERP-PDF für Peppol anhängen
ReplacePeppolPdf|Replace ERP PDF for Peppol|Remplacer le PDF ERP pour Peppol|ERP-PDF für Peppol ersetzen
PeppolPdfValidationQueued|PDF archived. The transmission copy is being rebuilt and validated; refresh before sending. The original XML is unchanged.|PDF archivé. La copie d’envoi est reconstruite et validée ; actualisez avant l’envoi. Le XML original reste inchangé.|PDF archiviert. Die Versandkopie wird neu erstellt und validiert. Vor dem Versand aktualisieren. Die Original-XML bleibt unverändert.
PeppolPdfValidationRequired|The current ERP PDF has not been validated in the transmission XML. Revalidate this document, then review and confirm sending again.|Le PDF ERP actuel n’a pas été validé dans le XML d’envoi. Relancez la validation, puis vérifiez et confirmez l’envoi.|Die aktuelle ERP-PDF wurde noch nicht in der Versand-XML validiert. Dokument erneut validieren, danach Versand prüfen und bestätigen.
PeppolTransmissionChanged|The transmission copy changed since review. Refresh and confirm the current document again.|La copie d’envoi a changé depuis la vérification. Actualisez et confirmez le document actuel.|Die Versandkopie hat sich seit der Prüfung geändert. Aktualisieren und das aktuelle Dokument erneut bestätigen.
PeppolPdfSignedXml|A PDF cannot be embedded into signed XML. Export an unsigned UBL from your ERP system; the archived original is unchanged.|Impossible d’intégrer un PDF dans un XML signé. Exportez un UBL non signé depuis votre ERP ; l’original archivé reste inchangé.|In signierte XML kann keine PDF eingebettet werden. Unsignierte UBL aus dem ERP-System exportieren; das archivierte Original bleibt unverändert.
PeppolPdfNameConflict|The original XML already contains an attachment with this filename. Choose a distinct filename for the ERP PDF.|Le XML original contient déjà une pièce jointe avec ce nom. Choisissez un nom différent pour le PDF ERP.|Die Original-XML enthält bereits einen Anhang mit diesem Dateinamen. Wählen Sie für die ERP-PDF einen anderen Namen.
PeppolPdfTooLarge|The XML with the Base64 PDF exceeds the 50 MB transmission limit. Use a smaller ERP PDF.|Le XML avec le PDF en Base64 dépasse la limite d’envoi de 50 Mo. Utilisez un PDF ERP plus petit.|Die XML mit Base64-PDF überschreitet die Versandgrenze von 50 MB. Verwenden Sie eine kleinere ERP-PDF.
PeppolEmbeddedAttachments|Attachments embedded in the transmission XML|Pièces jointes intégrées au XML d’envoi|In der Versand-XML eingebettete Anhänge
PeppolNoEmbeddedAttachments|No embedded attachments.|Aucune pièce jointe intégrée.|Keine eingebetteten Anhänge.
ValidationTransmission|Transmission copy including attachments|Copie d’envoi avec pièces jointes|Versandkopie inklusive Anhänge
EmbeddedDocuments|Embedded attachments|Pièces jointes intégrées|Eingebettete Anhänge
EmbeddedDocumentsHint|Files embedded in the received XML. Select a file and save it. External links are not fetched; files are not opened automatically.|Fichiers intégrés au XML reçu. Sélectionnez un fichier pour l’enregistrer. Les liens externes ne sont pas chargés ; aucun fichier n’est ouvert automatiquement.|In der empfangenen XML eingebettete Dateien. Datei auswählen und speichern. Externe Links werden nicht abgerufen; Dateien werden nicht automatisch geöffnet.
EmbeddedNone|The received XML contains no embedded files.|Le XML reçu ne contient aucun fichier intégré.|Die empfangene XML enthält keine eingebetteten Dateien.
EmbeddedSize|Size|Taille|Größe
EmbeddedCount|Attachments:|Pièces jointes :|Anhänge:
EmbeddedMime|File type (MIME)|Type de fichier (MIME)|Dateityp (MIME)
EmbeddedReady|Available|Disponible|Verfügbar
EmbeddedOriginalName|Filename in the XML|Nom dans le XML|Dateiname in der XML
EmbeddedReference|Supporting document reference|Référence du document joint|Belegreferenz
EmbeddedSourceHash|Source XML SHA-256|SHA-256 du XML source|SHA-256 der Quell-XML
EmbeddedLoadFailed|Attachments could not be loaded or saved. Refresh and check the message below.|Impossible de charger ou d’enregistrer les pièces jointes. Actualisez et consultez le message ci-dessous.|Anhänge konnten nicht geladen oder gespeichert werden. Aktualisieren und die Meldung unten prüfen.
EmbeddedTypeUnsupported|Unsupported attachment type. The original XML remains available.|Type de pièce jointe non pris en charge. Le XML original reste disponible.|Nicht unterstützter Dateityp. Die Original-XML bleibt verfügbar.
EmbeddedFileTooLarge|Attachment exceeds the extraction size limit.|La pièce jointe dépasse la limite d’extraction.|Der Anhang überschreitet die Größenbegrenzung für die Extraktion.
EmbeddedEmptyFile|The attachment is empty.|La pièce jointe est vide.|Der Anhang ist leer.
EmbeddedInvalidBase64|The embedded file is not valid Base64. Download the original XML as evidence.|Le fichier intégré contient un Base64 invalide. Téléchargez le XML original comme preuve.|Die eingebettete Datei enthält ungültiges Base64. Original-XML als Nachweis herunterladen.
EmbeddedCountLimit|Only the first 100 embedded files are listed. The original XML retains all content.|Seuls les 100 premiers fichiers sont affichés. Le XML original conserve tout le contenu.|Es werden nur die ersten 100 eingebetteten Dateien angezeigt. Die Original-XML enthält weiterhin den gesamten Inhalt.
EmbeddedSourceTooLarge|The XML exceeds the 50 MB attachment extraction limit.|Le XML dépasse la limite d’extraction de 50 Mo.|Die XML überschreitet die Extraktionsgrenze von 50 MB.
EmbeddedXmlUnreadable|Attachments cannot be read from this XML.|Impossible de lire les pièces jointes de ce XML.|Aus dieser XML können keine Anhänge gelesen werden.
EmbeddedIncomingOnly|Embedded file downloads are available for received documents.|Les fichiers intégrés sont disponibles pour les documents reçus.|Eingebettete Dateien können bei empfangenen Dokumenten heruntergeladen werden.
EmbeddedFileUnavailable|This embedded file is unavailable. Refresh the attachment list.|Ce fichier intégré n’est pas disponible. Actualisez la liste.|Dieser eingebettete Anhang ist nicht verfügbar. Anhangliste aktualisieren.
EmbeddedSourceChanged|The source XML changed since review. Refresh the attachment list.|Le XML source a changé depuis la vérification. Actualisez la liste.|Die Quell-XML hat sich seit der Prüfung geändert. Anhangliste aktualisieren.
AddPdfFiles|Add PDF files|Ajouter des fichiers PDF|PDF-Dateien hinzufügen
ReplacePdfFiles|Replace all attached PDFs|Remplacer tous les PDF joints|Alle PDF-Anhänge ersetzen
ReplacePdfFilesConfirm|Replace all currently attached PDFs with the files you choose? The old files will remain in the archive.|Remplacer tous les PDF joints par les fichiers sélectionnés ? Les anciens fichiers resteront dans les archives.|Alle aktuellen PDF-Anhänge durch die ausgewählten Dateien ersetzen? Die bisherigen Dateien bleiben im Archiv.
OutgoingPdfs|PDF attachments|PDF joints|PDF-Anhänge
OutgoingPdfsHint|PDF files attached to this document. Select a file to save a copy.|PDF joints à ce document. Sélectionnez un fichier pour en enregistrer une copie.|PDF-Anhänge zu diesem Dokument. Wählen Sie eine Datei aus, um eine Kopie zu speichern.
NoOutgoingPdfs|No PDF files have been attached to this document.|Aucun PDF n’est joint à ce document.|Für dieses Dokument wurden noch keine PDF-Dateien angehängt.
PdfAttachmentDuplicate|A PDF with this filename is already selected or attached. Choose a different name or replace the current attachments.|Un PDF portant ce nom est déjà sélectionné ou joint. Choisissez un autre nom ou remplacez les pièces jointes actuelles.|Eine PDF mit diesem Dateinamen ist bereits ausgewählt oder angehängt. Wählen Sie einen anderen Dateinamen oder ersetzen Sie die aktuellen Anhänge.
PdfUploadBatchLimit|Upload up to 59 MB at a time. Select fewer files and add the rest in another upload.|Téléversez jusqu’à 59 Mo à la fois. Sélectionnez moins de fichiers, puis ajoutez les autres dans un autre envoi.|Laden Sie bis zu 59 MB auf einmal hoch. Wählen Sie weniger Dateien und fügen Sie die restlichen später hinzu.
Overview|Overview|Vue d’ensemble|Übersicht
ConfirmFallbackSend|Send email|Envoyer l’e-mail|E-Mail senden
AttachErpPdf|Attach ERP PDF|Joindre le PDF ERP|ERP-PDF anhängen
ReplaceErpPdf|Replace ERP PDF|Remplacer le PDF ERP|ERP-PDF ersetzen
RefreshAttachments|Refresh attachments|Actualiser les pièces jointes|Anhänge aktualisieren
OriginalXmlEmail|Customer email in original XML|E-mail client dans le XML original|Kunden-E-Mail in der Original-XML
TestMailboxLocked|TEST: actual delivery goes only to the saved company test mailbox. Administrators can change it in Settings → Email.|TEST : l’envoi réel est limité à la boîte de test enregistrée. Les administrateurs peuvent la modifier dans Paramètres → E-mail.|TEST: Der Versand geht ausschließlich an das gespeicherte Firmen-Testpostfach. Administratoren können es unter Einstellungen → E-Mail ändern.
XmlEmailReviewHint|Address read from the original XML. Review it before sending.|Adresse lue dans le XML original. Vérifiez-la avant l’envoi.|Adresse aus der Original-XML übernommen. Vor dem Versand prüfen.
XmlEmailMissingHint|No usable customer email was found in the original XML. Enter and review the address.|Aucune adresse client utilisable dans le XML original. Saisissez et vérifiez l’adresse.|Keine verwendbare Kunden-E-Mail in der Original-XML gefunden. Adresse eingeben und prüfen.
MailXmlAttachment|UBL XML document|Document XML UBL|UBL-XML-Dokument
MailErpPdfAttachment|ERP invoice PDF — original file|PDF de facture ERP — fichier original|ERP-Rechnungs-PDF — Originaldatei
MailRenderedPdfAttachment|Generated UBL PDF rendering|Représentation PDF générée de l’UBL|Erzeugte PDF-Darstellung der UBL
ErpPdfMailHint|Attach your ERP PDF manually. Generated PDF renderings are never attached automatically. The XML is always included.|Joignez manuellement le PDF de votre ERP. Les PDF générés ne sont jamais joints automatiquement. Le XML est toujours inclus.|Fügen Sie Ihre ERP-PDF selbst hinzu. Erzeugte PDF-Darstellungen werden nie automatisch angehängt. Die XML wird immer mitgesendet.
PdfAttachPersistsHint|Attaching saves the PDF to the document archive immediately. Cancel stops email submission; the attachment stays archived.|L’ajout archive immédiatement le PDF. Annuler empêche l’envoi de l’e-mail ; le PDF reste archivé.|Anhängen speichert die PDF sofort im Dokumentarchiv. Abbrechen verhindert den E-Mail-Versand; die PDF bleibt archiviert.
PdfAttachBeforeDelivery|PDF attachments cannot be changed during queued, uncertain or completed delivery. Refresh and check the document status.|Les PDF ne peuvent pas être modifiés pendant un envoi en attente, incertain ou terminé. Actualisez et vérifiez l’état.|PDF-Anhänge können bei vorgemerktem, ungewissem oder abgeschlossenem Versand nicht geändert werden. Aktualisieren und Dokumentstatus prüfen.
PdfFileLimit|Choose a PDF file no larger than 25 MB.|Choisissez un fichier PDF de 25 Mo maximum.|Wählen Sie eine PDF-Datei mit höchstens 25 MB.
EmailAttachmentsChanged|The attachments changed since review. Reopen the email review and confirm the current files.|Les pièces jointes ont changé. Rouvrez l’aperçu de l’e-mail et vérifiez les fichiers actuels.|Die Anhänge haben sich seit Ihrer Prüfung geändert. Öffnen Sie die E-Mail-Prüfung erneut und bestätigen Sie die aktuellen Dateien.
ServerNotApproved|Ask IT to approve this HTTPS address for Windows sign-in.|Demandez au service informatique d’autoriser cette adresse HTTPS pour la connexion Windows.|Bitte lassen Sie diese HTTPS-Adresse von der IT für die Windows-Anmeldung freigeben.
Test.SimulateRecipientMissing|Simulate an unregistered recipient|Simuler un destinataire non enregistré|Empfänger nicht registriert simulieren
SimulationSettingsHint|Test only. Save before checking a document recipient. Skips the Digiteal recipient lookup and blocks Test Peppol sending, including queued sends. Email fallback still requires approval and sends a REAL email only to the saved company test mailbox. Disable this before selecting Live.|Test uniquement. Enregistrez avant de vérifier un destinataire. La recherche Digiteal est simulée et les envois Peppol Test, même en attente, sont bloqués. L’e-mail nécessite une confirmation et est RÉELLEMENT envoyé uniquement à la boîte de test enregistrée. Désactivez avant le mode réel.|Nur Test. Vor der Empfängerprüfung speichern. Überspringt die Digiteal-Abfrage und sperrt Test-Peppol-Sendungen, auch bereits vorgemerkte. E-Mail-Fallback erfordert Ihre Freigabe und sendet eine ECHTE E-Mail ausschließlich an das gespeicherte Firmen-Testpostfach. Vor dem Wechsel zu Live ausschalten.
SimulationBadge|TEST · Recipient absence simulated|TEST · Absence du destinataire simulée|TEST · Empfängerabwesenheit simuliert
SimulationLookupLabel|SIMULATED recipient absence — no Digiteal lookup|Absence SIMULÉE — aucune recherche Digiteal|SIMULIERTE Empfängerabwesenheit — keine Digiteal-Abfrage
SimulationDocumentNotice|TEST SIMULATION: check the recipient to simulate absence. No Peppol transmission. Approved fallback sends a REAL email to the saved company test mailbox. Peppol-only policies still apply.|SIMULATION TEST : vérifiez le destinataire pour simuler son absence. Aucun envoi Peppol. Le repli approuvé envoie un VRAI e-mail à la boîte de test enregistrée. Les restrictions Peppol restent applicables.|TEST-SIMULATION: Empfänger prüfen, um dessen Abwesenheit zu simulieren. Kein Peppol-Versand. Der freigegebene Fallback sendet eine ECHTE E-Mail an das gespeicherte Firmen-Testpostfach. Peppol-only-Richtlinien gelten weiterhin.
SimulationHistoricalNotice|This document has a SIMULATED recipient-absence result, not proof of a Digiteal lookup. See history for actual email submission outcomes.|Ce document contient un résultat d’absence SIMULÉ, et non une preuve de recherche Digiteal. Consultez l’historique des envois e-mail réels.|Dieses Dokument enthält eine SIMULIERTE Empfängerabwesenheit, keinen Nachweis einer Digiteal-Abfrage. Tatsächliche E-Mail-Ergebnisse stehen im Verlauf.
SimulationEmailNotice|TEST SIMULATION: recipient absence was simulated, not confirmed by Digiteal. Confirming sends a REAL email with the listed attachments to the saved company test mailbox. Mail-server acceptance does not prove inbox delivery.|SIMULATION TEST : l’absence est simulée, non confirmée par Digiteal. Confirmer envoie un VRAI e-mail avec les pièces jointes à la boîte de test enregistrée. L’acceptation SMTP ne prouve pas la réception.|TEST-SIMULATION: Die Empfängerabwesenheit wurde simuliert und nicht von Digiteal bestätigt. Ihre Bestätigung sendet eine ECHTE E-Mail mit den aufgeführten Anhängen an das gespeicherte Firmen-Testpostfach. SMTP-Annahme bestätigt keinen Posteingang.
SimulationDisabledRecheck|Test simulation is disabled. Check the recipient again before approving fallback.|La simulation est désactivée. Vérifiez à nouveau le destinataire avant d’approuver l’e-mail.|Die Test-Simulation ist ausgeschaltet. Prüfen Sie den Empfänger erneut, bevor Sie den E-Mail-Fallback freigeben.
SimulationTestOnly|Recipient simulation is available only in Test. Disable it before selecting Live.|La simulation est réservée au Test. Désactivez-la avant le mode réel.|Die Empfängersimulation ist nur in Test verfügbar. Vor dem Wechsel zu Live ausschalten.
History.Recipient lookup simulated|SIMULATED recipient absence — no provider request|Absence SIMULÉE — aucune requête au prestataire|SIMULIERTE Empfängerabwesenheit — keine Anbieterabfrage
History.Test recipient simulation enabled|Test simulation enabled|Simulation Test activée|Test-Simulation eingeschaltet
History.Test recipient simulation disabled|Test simulation disabled|Simulation Test désactivée|Test-Simulation ausgeschaltet
History.Simulated fallback email prepared|Simulated fallback: actual email prepared|Repli simulé : véritable e-mail préparé|Simulierter Fallback: echte E-Mail vorbereitet
History.Peppol send blocked by simulation|Peppol sending blocked by Test simulation|Envoi Peppol bloqué par la simulation|Peppol-Versand durch Test-Simulation gesperrt
History.Simulated fallback cancelled|Simulated fallback cancelled before SMTP submission|Repli simulé annulé avant l’envoi SMTP|Simulierter Fallback vor der SMTP-Übermittlung abgebrochen
ConfirmUploadTitle|Review dropped files|Vérifier les fichiers déposés|Abgelegte Dateien prüfen
ConfirmUploadCount|Upload {0} XML file(s)?|Importer {0} fichier(s) XML ?|{0} XML-Datei(en) hochladen?
ConfirmUploadHint|Review these files before uploading. Confirm to archive and validate them. Sending requires a separate approval.|Vérifiez les fichiers avant l’importation. Confirmez pour les archiver et les valider. L’envoi nécessite une approbation séparée.|Prüfen Sie die Dateien vor dem Hochladen. Nach Ihrer Bestätigung werden sie archiviert und validiert. Der Versand erfordert eine separate Freigabe.
ConfirmUpload|Confirm upload|Confirmer l’importation|Hochladen bestätigen
DeleteDraft|Delete unsent document|Supprimer le document non envoyé|Nicht versendetes Dokument löschen
DeleteDraftConfirm|Delete this unsent document from the workspace? Original files and audit history are retained. Importing the same XML again restores the draft and queues validation.|Supprimer ce document non envoyé de l’espace de travail ? Les originaux et l’historique sont conservés. Réimporter le même XML restaure le brouillon et relance la validation.|Dieses nicht versendete Dokument aus dem Arbeitsbereich löschen? Originaldateien und Prüfverlauf bleiben erhalten. Ein erneuter Import derselben XML stellt den Entwurf wieder her und startet die Validierung.
DeleteDraftBlocked|Deletion is only available for unsent outgoing documents without delivery attempts. Wait for running validation to finish.|La suppression concerne uniquement les documents sortants sans tentative d’envoi. Attendez la fin d’une validation en cours.|Nur nicht versendete Ausgangsdokumente ohne Versandversuch können gelöscht werden. Warten Sie gegebenenfalls das Ende der laufenden Validierung ab.
DraftDeleted|Unsent document deleted.|Document non envoyé supprimé.|Nicht versendetes Dokument gelöscht.
Deleted|Deleted|Supprimé|Gelöscht
DropRelease|Release to review the files before uploading.|Relâchez pour vérifier les fichiers avant l’importation.|Loslassen, um die Dateien vor dem Hochladen zu prüfen.
Cancelled|Cancelled|Annulé|Abgebrochen
DropBusy|Please wait until the current import has finished.|Veuillez attendre la fin de l’importation en cours.|Bitte warten Sie, bis der aktuelle Import abgeschlossen ist.
DropXmlOnly|Drop up to 25 XML files from File Explorer. Folders and other file types are not supported.|Déposez jusqu’à 25 fichiers XML depuis l’Explorateur. Les dossiers et autres types ne sont pas acceptés.|Bis zu 25 XML-Dateien aus dem Explorer ablegen. Ordner und andere Dateitypen werden nicht unterstützt.
DropUnavailable|A selected file cannot be read. Check that it still exists and that you have access.|Un fichier sélectionné est inaccessible. Vérifiez son existence et vos droits d’accès.|Eine ausgewählte Datei kann nicht gelesen werden. Prüfen Sie, ob sie noch vorhanden ist und Sie Zugriff haben.
DirectoryWebsite|Website|Site web|Webseite
DirectoryAdditional|Additional information|Informations complémentaires|Weitere Informationen
DirectoryProfile|Specification|Spécification|Spezifikation
DirectoryFormat|Format / version|Format / version|Format / Version
DirectoryCustomization|Customization identifier|Identifiant de personnalisation|Anpassungskennung
DirectoryUnknownType|Other document type|Autre type de document|Anderer Dokumenttyp
DirectoryNoTypes|No document types published in this entry.|Aucun type de document publié pour cette entrée.|Für diesen Eintrag sind keine Dokumenttypen veröffentlicht.
DirectorySupportNotice|Published directory information. Actual delivery support is checked through Digiteal before sending.|Informations publiées dans l’annuaire. La prise en charge effective est vérifiée via Digiteal avant l’envoi.|Veröffentlichte Verzeichnisangaben. Die tatsächliche Empfangsunterstützung wird vor dem Versand über Digiteal geprüft.
SendReviewTitle|Review Peppol delivery|Vérifier l’envoi Peppol|Peppol-Versand prüfen
ActualPeppolRecipient|Actual Peppol recipient|Destinataire Peppol effectif|Tatsächlicher Peppol-Empfänger
OriginalInvoiceRecipient|Customer in the original invoice|Client de la facture originale|Kunde in der Originalrechnung
SendTestRouting|TEST: delivery goes only to your company. The original invoice remains unchanged.|TEST : l’envoi est destiné uniquement à votre entreprise. La facture originale reste inchangée.|TEST: Der Versand geht ausschließlich an Ihre Firma. Die Originalrechnung bleibt unverändert.
SendLiveRouting|LIVE: delivery goes to the recipient in the invoice.|RÉEL : l’envoi est destiné au destinataire de la facture.|LIVE: Der Versand geht an den Empfänger in der Rechnung.
RecipientSourceNotice|Recipient details come from the XML prepared for sending, not from a Peppol directory company profile. Sending still checks recipient support.|Ces informations proviennent du XML préparé pour l’envoi, et non d’une fiche d’annuaire Peppol. La prise en charge est vérifiée lors de l’envoi.|Die Empfängerdaten stammen aus der für den Versand vorbereiteten XML-Datei, nicht aus einem Peppol-Verzeichnisprofil. Beim Senden wird die Empfangsberechtigung erneut geprüft.
SendRecipientUnavailable|The sending recipient could not be verified. Revalidate the document and try again.|Le destinataire de l’envoi n’a pas pu être vérifié. Validez à nouveau le document.|Der Versandempfänger konnte nicht geprüft werden. Validieren Sie das Dokument erneut.
RecipientNameUnavailable|Company name not provided in XML|Nom d’entreprise absent du XML|Firmenname in der XML-Datei nicht angegeben
LookupSupported|The recipient supports this document. Nothing has been sent yet.|Le destinataire accepte ce type de document. Aucun envoi n’a encore eu lieu.|Der Empfänger unterstützt dieses Dokument. Es wurde noch nichts versendet.
LookupMissing|The recipient is not registered. Reviewed email fallback is available.|Le destinataire n’est pas enregistré. Un envoi par e-mail peut être approuvé.|Der Empfänger ist nicht registriert. E-Mail-Fallback ist nach Prüfung und Freigabe möglich.
LookupMissingRestricted|The recipient is not registered. Email fallback is blocked by the delivery policy.|Le destinataire n’est pas enregistré. La politique de livraison interdit l’envoi par e-mail.|Der Empfänger ist nicht registriert. Die Versandrichtlinie sperrt den E-Mail-Fallback.
LookupUnsupported|The recipient does not support this document type or process. Email fallback is unavailable.|Le destinataire ne prend pas en charge ce type de document ou processus. Le repli par e-mail est indisponible.|Der Empfänger unterstützt diesen Dokumenttyp oder Prozess nicht. E-Mail-Fallback ist nicht verfügbar.
LookupChanged|The document status changed. Review the current status before sending.|L’état du document a changé. Vérifiez-le avant l’envoi.|Der Dokumentstatus hat sich geändert. Prüfen Sie ihn vor dem Versand.
Minimize|Minimize|Réduire|Minimieren
Maximize|Maximize / restore|Agrandir / restaurer|Maximieren / wiederherstellen
Close|Close|Fermer|Schließen
Current|Current status|État actuel|Aktueller Stand
Last30Days|Last 30 days|30 derniers jours|Letzte 30 Tage
PendingOutgoing|Awaiting completion|En attente de traitement|Versand ausstehend
RecentIncoming|Received|Reçus|Eingegangen
RecentDelivered|Delivered|Transmis|Zugestellt
DashboardWelcome|Everything at a glance|Tout en un coup d’œil|Alles im Blick
DashboardHint|Your company’s document activity, delivery outcomes and next steps.|Les documents de votre entreprise, leurs envois et les prochaines étapes.|Dokumente, Zustellungen und nächste Schritte Ihres Unternehmens.
ImportShortcut|Import documents|Importer des documents|Dokumente importieren
RecentActivity|Recent activity|Activité récente|Letzte Aktivitäten
AllDocuments|View archive|Voir les archives|Zum Archiv
Activity|Activity|Activité|Aktivität
ActivityEmpty|Your workspace is ready|Votre espace est prêt|Ihr Arbeitsbereich ist bereit
DashboardEmptyHint|Document activity appears here after your first import or incoming invoice.|L’activité apparaît après votre premier import ou la réception d’une facture.|Nach dem ersten Import oder Rechnungseingang sehen Sie hier Ihre Aktivitäten.
Subtitle.Overview|Company-wide activity and items that need your attention.|Activité de l’entreprise et éléments à vérifier.|Unternehmensweite Aktivitäten und offene Aufgaben.
Subtitle.Send|Import UBL files, review validation and approve delivery.|Importez les fichiers UBL, vérifiez la validation et confirmez l’envoi.|UBL-Dateien importieren, Validierung prüfen und Versand freigeben.
Subtitle.Inbox|Incoming invoices and credit notes, securely archived.|Factures et avoirs reçus, archivés en sécurité.|Eingegangene Rechnungen und Gutschriften, sicher archiviert.
Subtitle.Archive|Search all documents and retrieve their delivery evidence.|Recherchez vos documents et retrouvez les preuves d’envoi.|Alle Dokumente durchsuchen und Versandnachweise abrufen.
Subtitle.Settings|Manage company details and service connections.|Gérez l’entreprise et les connexions aux services.|Unternehmensdaten und Dienstverbindungen verwalten.
Channel|Delivery method|Mode d’envoi|Versandart
Direction|Direction|Sens|Richtung
AllDirections|All directions|Tous les sens|Alle Richtungen
Filter.pending|Filter: awaiting completion|Filtre : en attente de traitement|Filter: Versand ausstehend
Filter.attention|Filter: needs attention|Filtre : à vérifier|Filter: zu prüfen
Filter.received-recent|Filter: received in the last 30 days|Filtre : reçus sur les 30 derniers jours|Filter: Eingang in den letzten 30 Tagen
Filter.delivered-recent|Filter: delivered in the last 30 days|Filtre : transmis sur les 30 derniers jours|Filter: Zustellung in den letzten 30 Tagen
Incoming|Incoming|Entrants|Eingang
Outgoing|Outgoing|Sortants|Ausgang
Supplier|Supplier|Fournisseur|Lieferant
Customer|Customer|Client|Kunde
ResetFilters|Reset filters|Réinitialiser|Filter zurücksetzen
ResultsCount|{0}–{1} of {2} documents|{0}–{1} sur {2} documents|{0}–{1} von {2} Dokumenten
NoMatches|No matching documents|Aucun résultat|Keine passenden Dokumente
NoMatchesHint|Try a different search or reset the filters.|Modifiez la recherche ou réinitialisez les filtres.|Versuchen Sie eine andere Suche oder setzen Sie die Filter zurück.
DocumentsEmpty|No documents yet|Aucun document|Noch keine Dokumente
InboxEmpty|Your inbox is empty|Votre boîte de réception est vide|Ihr Posteingang ist leer
InboxEmptyHint|New documents appear automatically when received through Digiteal.|Les nouveaux documents reçus via Digiteal apparaissent automatiquement.|Neue über Digiteal empfangene Dokumente erscheinen hier automatisch.
SendEmptyHint|Drop XML files here or choose UBL files above. Originals are archived before validation.|Déposez les fichiers XML ici ou sélectionnez-les ci-dessus. Les originaux sont archivés avant validation.|XML-Dateien hier ablegen oder oben auswählen. Originale werden vor der Validierung archiviert.
ArchiveEmptyHint|Imported and received documents will be available here with their history.|Les documents importés et reçus seront disponibles ici avec leur historique.|Importierte und empfangene Dokumente finden Sie hier mit ihrem Verlauf.
File|File|Fichier|Datei
Waiting|Waiting|En attente|Wartet
Uploading|Uploading…|Import en cours…|Wird hochgeladen …
Validating|Archived · validating…|Archivé · validation…|Archiviert · wird validiert …
DuplicateUpload|Already archived|Déjà archivé|Bereits archiviert
ImportLimit|Choose up to 25 XML files, each no larger than 25 MB.|Choisissez jusqu’à 25 fichiers XML de 25 Mo maximum chacun.|Wählen Sie bis zu 25 XML-Dateien mit jeweils höchstens 25 MB aus.
Connecting|Connecting with your Windows account…|Connexion avec votre compte Windows…|Verbindung mit Ihrem Windows-Konto wird hergestellt …
Connected|Connected to company server|Connecté au serveur de l’entreprise|Mit Firmenserver verbunden
ConnectionProblem|Connection needs attention|Connexion à vérifier|Verbindung prüfen
UpdatedAt|Updated|Actualisé à|Aktualisiert um
TestBadge|TEST · company deliveries|TEST · envois internes|TEST · Versand an eigene Firma
LiveBadge|LIVE · customer deliveries|PRODUCTION · envois clients|LIVE · Versand an Kunden
PreviewOnly|UI PREVIEW · example data · no server connection|APERÇU · données d’exemple · sans connexion|VORSCHAU · Beispieldaten · keine Serververbindung
InvalidDate|Enter a valid date in the displayed format.|Saisissez une date valide au format indiqué.|Geben Sie ein gültiges Datum im angezeigten Format ein.
InvalidDateRange|Check the dates. The start date must not follow the end date.|Vérifiez les dates. La date de début doit précéder la date de fin.|Prüfen Sie die Datumsangaben. Das Anfangsdatum darf nicht nach dem Enddatum liegen.
Today|Today|Aujourd’hui|Heute
Clear|Clear|Effacer|Löschen
CompanySection|Company|Entreprise|Unternehmen
CompanyHint|These details identify your company and are used for test copies.|Ces informations identifient votre entreprise et les copies de test.|Diese Angaben identifizieren Ihr Unternehmen und werden für Testkopien verwendet.
TestSection|Digiteal Test|Digiteal Test|Digiteal Test
TestSettingsHint|Development deliveries always return to your own company. Leave passwords blank to keep them.|Les envois de test reviennent à votre entreprise. Un mot de passe vide reste inchangé.|Testsendungen gehen immer an die eigene Firma. Leere Passwortfelder behalten vorhandene Werte.
LiveSection|Digiteal Live|Digiteal Production|Digiteal Live
LiveSettingsHint|Live delivery requires a server deployment gate and explicit administrator confirmation.|La production exige l’activation sur le serveur et la confirmation de l’administrateur.|Der Live-Versand erfordert die Freigabe am Server und eine ausdrückliche Administratorbestätigung.
EmailSection|Email|E-mail|E-Mail
EmailSettingsHint|Use your company’s SMTP service. Test emails only use the configured test mailbox.|Utilisez le SMTP de l’entreprise. Les tests utilisent uniquement la boîte de test.|Verwenden Sie den Firmen-SMTP-Dienst. Test-E-Mails gehen ausschließlich an das Testpostfach.
WebhookSection|Webhooks|Webhooks|Webhooks
WebhookSettingsHint|Enter the public HTTPS hostname. The app adds /webhooks/test or /webhooks/live. Choose separate callback credentials for Test and Live. Empty password fields retain saved values. Save before configuring or checking the provider.|Saisissez le nom d’hôte HTTPS public. L’application ajoute /webhooks/test ou /webhooks/live. Choisissez des identifiants de rappel distincts pour Test et Production. Un mot de passe vide conserve la valeur enregistrée. Enregistrez avant de configurer ou vérifier.|Öffentlichen HTTPS-Hostnamen eingeben. Die App ergänzt /webhooks/test bzw. /webhooks/live. Getrennte Rückruf-Zugangsdaten für Test und Live wählen. Leere Passwortfelder behalten gespeicherte Werte. Vor der Konfiguration oder Prüfung speichern.
ArchiveSection|Retention|Conservation|Aufbewahrung
ArchiveSettingsHint|Documents and evidence are retained. There is no automatic deletion in this release.|Documents et preuves sont conservés. Aucune suppression automatique.|Dokumente und Nachweise bleiben erhalten. In dieser Version gibt es keine automatische Löschung.
ServerUpdateNeeded|The server needs the Peppol 1.1 update. Install the server package first.|Le serveur nécessite la mise à jour Peppol 1.1. Installez d’abord le paquet serveur.|Der Server benötigt das Peppol-Update 1.1. Installieren Sie zuerst das Serverpaket.
Event.Imported|Document imported|Document importé|Dokument importiert
Event.Document received|Document received|Document reçu|Dokument empfangen
Event.Delivery confirmed|Delivery confirmed|Transmission confirmée|Zustellung bestätigt
Event.Validation blocked|Validation needs attention|Validation à vérifier|Validierung prüfen
Event.Validation completed|Validation completed|Validation terminée|Validierung abgeschlossen
Event.Sending approved|Sending approved|Envoi autorisé|Versand freigegeben
Event.Submitted|Submitted to Digiteal|Soumis à Digiteal|An Digiteal übermittelt
Event.Delivery notification|Delivery status updated|Statut d’envoi actualisé|Versandstatus aktualisiert
Event.Recipient lookup|Recipient checked|Destinataire vérifié|Empfänger geprüft
Event.Email approved|Email approved|E-mail autorisé|E-Mail freigegeben
Event.Accepted by mail server|Accepted by mail server|Accepté par le serveur de messagerie|Vom Mailserver angenommen
Event.Evidence exported|Evidence exported|Preuves exportées|Nachweise exportiert
Event.Duplicate import|Duplicate import detected|Doublon détecté|Doppelter Import erkannt
BusinessAccepted|Accepted by recipient|Accepté par le destinataire|Vom Empfänger akzeptiert
BusinessRejected|Rejected by recipient|Rejeté par le destinataire|Vom Empfänger abgelehnt
BusinessAcknowledged|Acknowledged by recipient|Accusé par le destinataire|Vom Empfänger bestätigt
BusinessInProcess|Being processed by recipient|En traitement chez le destinataire|Beim Empfänger in Bearbeitung
BusinessQuery|Recipient has a query|Demande du destinataire|Rückfrage des Empfängers
BusinessConditional|Conditionally accepted|Accepté sous conditions|Bedingt akzeptiert
BusinessPaid|Reported paid by recipient|Déclaré payé par le destinataire|Vom Empfänger als bezahlt gemeldet
FromDate|From|Du|Von
SelectDate|Choose date|Choisir une date|Datum wählen
ToDate|Until|Au|Bis
AllChannels|All delivery methods|Tous les modes d’envoi|Alle Versandarten
Previous|Previous|Précédent|Zurück
Next|Next|Suivant|Weiter
SendDocuments|Send documents|Envoyer des documents|Dokumente senden
Inbox|Inbox|Boîte de réception|Posteingang
Archive|Archive|Archives|Archiv
Settings|Settings|Paramètres|Einstellungen
SignOut|Sign out|Se déconnecter|Abmelden
TotalDocuments|Documents in this view|Documents dans cette vue|Dokumente in dieser Ansicht
Delivered|Delivered|Transmis|Zugestellt
NeedsAttention|Needs attention|À vérifier|Zu prüfen
ChooseFiles|Choose UBL files|Choisir des fichiers UBL|UBL-Dateien auswählen
PeppolRequired|Peppol required (B2G)|Peppol obligatoire (B2G)|Peppol erforderlich (B2G)
ImportSteps|1  Import     →     2  Review & validate     →     3  Send|1  Importer     →     2  Vérifier et valider     →     3  Envoyer|1  Importieren     →     2  Prüfen und validieren     →     3  Senden
DropHint|Drop UBL XML files anywhere on this page, or choose files to begin.|Déposez les fichiers XML UBL sur cette page ou choisissez des fichiers.|UBL-XML-Dateien auf dieser Seite ablegen oder Dateien auswählen.
Refresh|Refresh|Actualiser|Aktualisieren
OpenDocument|Open document|Ouvrir le document|Dokument öffnen
EmptyArchive|No documents yet. Import your first UBL file to begin.|Aucun document. Importez votre premier fichier UBL.|Noch keine Dokumente. Importieren Sie eine UBL-Datei.
Welcome|Your document workspace|Votre espace documentaire|Ihr Dokumentenbereich
LoginHint|Sign in with your company Windows account to manage invoices securely.|Connectez-vous avec votre compte Windows professionnel pour gérer les factures.|Melden Sie sich mit Ihrem Windows-Firmenkonto an, um Rechnungen zu verwalten.
ServerAddress|Company server address|Adresse du serveur de l’entreprise|Adresse des Firmenservers
Language|Language|Langue|Sprache
WindowsLogin|Continue with Windows account|Continuer avec le compte Windows|Mit Windows-Konto fortfahren
HttpsRequired|Enter a valid HTTPS server address.|Saisissez une adresse de serveur HTTPS valide.|Geben Sie eine gültige HTTPS-Serveradresse ein.
AccessDenied|Your Windows account is not authorized. Contact your administrator.|Votre compte Windows n’est pas autorisé. Contactez votre administrateur.|Ihr Windows-Konto ist nicht berechtigt. Kontaktieren Sie Ihren Administrator.
RequestFailed|The request failed. Check the company server connection.|La demande a échoué. Vérifiez la connexion au serveur.|Die Anfrage ist fehlgeschlagen. Prüfen Sie die Serververbindung.
Number|Document|Document|Dokument
Party|Customer / supplier|Client / fournisseur|Kunde / Lieferant
Amount|Amount|Montant|Betrag
Currency|Currency|Devise|Währung
Status|Status|Statut|Status
Date|Date|Date|Datum
AllStatuses|All statuses|Tous les statuts|Alle Status
TestBanner|TEST • deliveries return to your company|TEST • envois vers votre entreprise|TEST • Versand an Ihr Unternehmen
LiveBanner|LIVE • real customer deliveries|PRODUCTION • envois réels aux clients|PRODUKTIV • echter Kundenversand
WorkspaceHint|Review documents, track delivery, and keep the evidence in one place.|Vérifiez les documents, suivez les envois et conservez les preuves.|Dokumente prüfen, Zustellungen verfolgen und Nachweise aufbewahren.
User|User|Utilisateur|Benutzer
Administrator|Administrator|Administrateur|Administrator
Working|Working…|Traitement en cours…|Wird bearbeitet…
Saved|Saved.|Enregistré.|Gespeichert.
Preview|Invoice preview|Aperçu de la facture|Rechnungsvorschau
Validation|Validation|Validation|Validierung
ValidationIntro|Review the validation result below. Correct invoice data in the ERP system, then export and import the corrected UBL. Provider rule messages are retained in their original language.|Consultez le résultat ci-dessous. Corrigez les données dans votre ERP, puis exportez et importez le fichier UBL corrigé. Les messages des règles sont conservés dans leur langue d’origine.|Prüfen Sie das Ergebnis unten. Rechnungsdaten im ERP-System korrigieren und die korrigierte UBL-Datei exportieren und importieren. Regelmeldungen bleiben in ihrer Originalsprache erhalten.
ValidationPassed|Validation passed|Validation réussie|Validierung erfolgreich
ValidationFailed|Validation failed — corrections required|Validation échouée — corrections nécessaires|Validierung fehlgeschlagen — Korrektur erforderlich
History|History & evidence|Historique et preuves|Verlauf und Nachweise
Files|Archived files|Fichiers archivés|Archivierte Dateien
Validate|Validate again|Valider à nouveau|Erneut validieren
CheckRecipient|Check recipient|Vérifier le destinataire|Empfänger prüfen
Send|Send via Peppol|Envoyer via Peppol|Über Peppol senden
Email|Email fallback|Envoi par e-mail|E-Mail-Ersatzversand
AttachPdf|Attach ERP PDF|Joindre le PDF de l’ERP|ERP-PDF anhängen
ExportEvidence|Export evidence|Exporter les preuves|Nachweise exportieren
ExportFile|Export selected file|Exporter le fichier sélectionné|Ausgewählte Datei exportieren
ConfirmSend|Send this document? Test deliveries go to your configured test participant.|Envoyer ce document ? En test, l’envoi est destiné au participant de test configuré.|Dieses Dokument senden? Im Test geht die Sendung an den eingerichteten Testteilnehmer.
Confirm|Confirm|Confirmer|Bestätigen
Cancel|Cancel|Annuler|Abbrechen
To|Recipient email|E-mail du destinataire|E-Mail des Empfängers
Subject|Subject|Objet|Betreff
Message|Message|Message|Nachricht
Attachments|Attachments|Pièces jointes|Anhänge
EmailNotice|The Peppol lookup is archived. Review the address, message, and attachments before sending. Mail-server acceptance does not prove receipt.|La recherche Peppol est archivée. Vérifiez l’adresse, le message et les pièces jointes. L’acceptation par le serveur ne prouve pas la réception.|Die Peppol-Abfrage ist archiviert. Adresse, Nachricht und Anhänge prüfen. Die Annahme durch den Mailserver belegt keinen Empfang.
Save|Save settings|Enregistrer les paramètres|Einstellungen speichern
Health|Service health & jobs|État du service et tâches|Dienststatus und Aufträge
ConfigureWebhooks|Configure Digiteal webhooks|Configurer les webhooks Digiteal|Digiteal-Webhooks konfigurieren
ConfirmWebhooks|Replace this environment’s Digiteal webhook subscriptions with this application’s subscriptions?|Remplacer les abonnements webhook de cet environnement par ceux de cette application ?|Webhook-Abonnements dieser Umgebung durch die Abonnements dieser Anwendung ersetzen?
ConfirmLive|Enable LIVE delivery? Real invoices can be sent to customers. Test documents remain in the test archive.|Activer la production ? Des factures réelles pourront être envoyées aux clients. Les documents de test restent séparés.|PRODUKTIV-Versand aktivieren? Echte Rechnungen können an Kunden gesendet werden. Testdokumente bleiben getrennt.
Imported|Awaiting validation|En attente de validation|Wartet auf Validierung
Invalid|Validation blocked|Validation bloquée|Validierung blockiert
Ready|Ready for review|Prêt à vérifier|Bereit zur Prüfung
RecipientMissing|Recipient not registered|Destinataire non inscrit|Empfänger nicht registriert
UnsupportedRecipient|Document type not supported|Type de document non pris en charge|Dokumenttyp nicht unterstützt
Queued|Queued for sending|En attente d’envoi|Zum Versand vorgemerkt
Submitting|Sending|Envoi en cours|Wird gesendet
Submitted|Submitted; awaiting outcome|Soumis ; résultat en attente|Übermittelt; Ergebnis ausstehend
Rejected|Sending failed|Échec de l’envoi|Versand fehlgeschlagen
OutcomeUnknown|Outcome unknown — review required|Résultat inconnu — vérification requise|Ergebnis unbekannt — Prüfung erforderlich
EmailQueued|Email queued|E-mail en attente|E-Mail vorgemerkt
EmailAccepted|Accepted by mail server|Accepté par le serveur de messagerie|Vom Mailserver angenommen
Received|Received|Reçu|Empfangen
InboxProcessed|Processed|Traité|Bearbeitet
InboxUnprocessed|Unprocessed|À traiter|Unbearbeitet
MarkInboxProcessed|Mark as processed|Marquer comme traité|Als bearbeitet markieren
ReopenInboxInvoice|Mark as unprocessed|Marquer comme à traiter|Als unbearbeitet markieren
InboxProcessingRequiresReceivedInvoice|Only received invoices can be marked as processed.|Seules les factures reçues peuvent être marquées comme traitées.|Nur empfangene Rechnungen können als bearbeitet markiert werden.
InboxProcessingStatusRequired|Select a processing status.|Sélectionnez un statut de traitement.|Wählen Sie einen Bearbeitungsstatus aus.
History.Inbox invoice marked processed|Invoice marked as processed|Facture marquée comme traitée|Rechnung als bearbeitet markiert
History.Inbox invoice reopened|Invoice marked as unprocessed|Facture marquée comme à traiter|Rechnung als unbearbeitet markiert
AllowResend|Review & unlock resend|Vérifier et autoriser un renvoi|Prüfen und erneuten Versand freigeben
ResendReason|Explain your provider check and why a new attempt is safe. Delivery may already have occurred.|Expliquez la vérification auprès du fournisseur et la raison du renvoi. L’envoi a peut-être déjà abouti.|Prüfung beim Anbieter und Grund für den erneuten Versand angeben. Die Zustellung könnte bereits erfolgt sein.
Retry|Retry selected failed job|Relancer la tâche en échec|Fehlgeschlagenen Auftrag wiederholen
FilterHint|Search document, company, amount or currency|Rechercher document, société, montant ou devise|Dokument, Firma, Betrag oder Währung suchen
SettingsHint|Secrets stay on the server. Leave password fields empty to keep existing values. AD groups and download hosts are configured by the server administrator.|Les secrets restent sur le serveur. Laissez les mots de passe vides pour les conserver. Les groupes AD et hôtes de téléchargement se configurent sur le serveur.|Zugangsdaten bleiben auf dem Server. Leere Passwortfelder behalten vorhandene Werte. AD-Gruppen und Download-Hosts werden am Server konfiguriert.
Company.Name|Company name|Nom de l’entreprise|Firmenname
Company.Street|Street|Rue|Straße
Company.City|City|Ville|Ort
Company.PostalCode|Postal code|Code postal|Postleitzahl
Company.Identifier|Company Peppol identifier|Identifiant Peppol de l’entreprise|Peppol-Kennung der Firma
Environment|Environment (Test / Live)|Environnement (Test / Live)|Umgebung (Test / Live)
Test.Username|Test API username|Utilisateur API de test|Test-API-Benutzer
Test.Password|Test API password|Mot de passe API de test|Test-API-Passwort
Live.Username|Live API username|Utilisateur API de production|Produktiv-API-Benutzer
Live.Password|Live API password|Mot de passe API de production|Produktiv-API-Passwort
Test.WebhookUsername|Test webhook username|Utilisateur webhook de test|Test-Webhook-Benutzer
Test.WebhookPassword|Test webhook password (20+ characters)|Mot de passe webhook de test (20 caractères minimum)|Test-Webhook-Passwort (mind. 20 Zeichen)
Live.WebhookUsername|Live webhook username|Utilisateur webhook de production|Produktiv-Webhook-Benutzer
Live.WebhookPassword|Live webhook password (20+ characters)|Mot de passe webhook de production (20 caractères minimum)|Produktiv-Webhook-Passwort (mind. 20 Zeichen)
Smtp.Host|SMTP server|Serveur SMTP|SMTP-Server
Smtp.Port|SMTP port|Port SMTP|SMTP-Port
Smtp.Username|SMTP username (optional)|Utilisateur SMTP (facultatif)|SMTP-Benutzer (optional)
Smtp.Password|SMTP password|Mot de passe SMTP|SMTP-Passwort
Smtp.From|Sender email address|Adresse e-mail d’expédition|Absenderadresse
Smtp.TestMailbox|Company test mailbox|Boîte e-mail de test de l’entreprise|Testpostfach der Firma
Webhook.PublicBaseUrl|Public webhook base URL|URL publique de base des webhooks|Öffentliche Webhook-Basisadresse
Live.Enabled|Enable Live environment|Activer la production|Produktivumgebung aktivieren
Database|Database|Base de données|Datenbank
ArchiveStorage|Archive storage|Stockage des archives|Archivspeicher
Worker|Background processing|Traitement en arrière-plan|Hintergrundverarbeitung
Available|Available|Disponible|Verfügbar
Unavailable|Check required|À vérifier|Prüfung erforderlich
PendingJobs|Pending jobs|Tâches en attente|Ausstehende Aufträge
FailedJobs|Failed jobs|Tâches en échec|Fehlgeschlagene Aufträge
FreeStorage|Free storage|Espace libre|Freier Speicher
LastWebhook|Last webhook|Dernier webhook|Letzter Webhook
Validator|Validation engine|Moteur de validation|Validierungsdienst
JobKind|Job type|Type de tâche|Auftragsart
Failures|Attempts failed|Tentatives en échec|Fehlversuche
ErrorDetails|Error details|Détails de l’erreur|Fehlerdetails
NavSend|Send documents|Envoi de documents|Dokumente senden
Event.Navision PDF attached|ERP PDF attached|PDF de l’ERP joint|ERP-PDF angehängt
Event.File exported|File exported|Fichier exporté|Datei exportiert
Event.Resend unlocked after review|Resend unlocked after review|Renvoi autorisé après vérification|Erneuter Versand nach Prüfung freigegeben
Event.Recipient lookup failed|Recipient lookup failed|Recherche du destinataire échouée|Empfängersuche fehlgeschlagen
Event.Revalidation requested|Validation requested|Validation demandée|Validierung angefordert
Event.Queued send cancelled|Queued sending cancelled|Envoi en attente annulé|Vorgemerkter Versand abgebrochen
Event.Submission started|Sending started|Envoi démarré|Versand gestartet
Event.Outcome unknown|Sending outcome unknown|Résultat de l’envoi inconnu|Versandergebnis unbekannt
Event.OutcomeUnknown|Sending outcome unknown|Résultat de l’envoi inconnu|Versandergebnis unbekannt
Event.Rejected|Sending failed|Envoi échoué|Versand fehlgeschlagen
Event.Queued email cancelled|Queued email cancelled|E-mail en attente annulé|Vorgemerkte E-Mail abgebrochen
Event.Email submission started|Email sending started|Envoi de l’e-mail démarré|E-Mail-Versand gestartet
Event.Email outcome unknown|Email outcome unknown|Résultat de l’e-mail inconnu|E-Mail-Ergebnis unbekannt
Event.Transport receipt received|Transport receipt received|Accusé de transport reçu|Transportquittung empfangen
Event.Interrupted submission|Sending interrupted; outcome unknown|Envoi interrompu ; résultat inconnu|Versand unterbrochen; Ergebnis unbekannt
Event.MLR_RECEIVED|Technical response received|Réponse technique reçue|Technische Antwort empfangen
Event.INVOICE_RESPONSE_RECEIVED|Invoice response received|Réponse à la facture reçue|Rechnungsantwort empfangen
Event.FUTURE_VALIDATION_FAILED|Future validation warning|Avertissement de validation future|Warnung zur künftigen Validierung
Outbox|Outbox|Boîte d’envoi|Postausgang
Partners|Business partners|Partenaires|Geschäftspartner
Subtitle.Outbox|All outgoing documents and their delivery status.|Tous les documents sortants et leur statut.|Alle ausgehenden Dokumente und ihr Versandstatus.
Subtitle.Partners|Customers, suppliers and their document history.|Clients, fournisseurs et leur historique.|Kunden, Lieferanten und ihre Dokumenthistorie.
PartnerSearch|Search company name or Peppol identifier|Rechercher nom ou identifiant Peppol|Firmenname oder Peppol-Kennung suchen
AllPartners|All partners|Tous les partenaires|Alle Geschäftspartner
BothRoles|Customer / supplier|Client / fournisseur|Kunde / Lieferant
PartnerRole|Role|Rôle|Rolle
LastActivity|Latest activity|Dernière activité|Letzte Aktivität
Identifier|Peppol identifier|Identifiant Peppol|Peppol-Kennung
PartnersEmpty|No matching partners. Partners appear automatically from archived documents.|Aucun partenaire correspondant. Les documents archivés alimentent cette liste.|Keine passenden Geschäftspartner. Diese werden aus archivierten Dokumenten ermittelt.
PartnerOpen|Open partner|Ouvrir le partenaire|Geschäftspartner öffnen
BackPartners|Back to partners|Retour aux partenaires|Zurück zu Geschäftspartnern
PeppolOnly|Peppol only — no email fallback|Peppol uniquement — sans e-mail|Nur Peppol — kein E-Mail-Fallback
PeppolOnlyHint|This partner requires Peppol. Email fallback is blocked.|Ce partenaire exige Peppol. Le recours à l’e-mail est bloqué.|Für diesen Geschäftspartner ist Peppol vorgeschrieben. E-Mail-Fallback ist gesperrt.
LegacyPeppolOnly|This document was previously marked Peppol-only. That restriction remains in force.|Ce document était réservé à Peppol. Cette restriction reste applicable.|Dieses Dokument wurde zuvor als Nur-Peppol markiert. Die Einschränkung bleibt bestehen.
FallbackHint|Peppol is always checked first. Email fallback requires a confirmed missing recipient and your approval.|Peppol est toujours vérifié en premier. L’e-mail exige un destinataire absent confirmé et votre accord.|Peppol wird immer zuerst geprüft. E-Mail-Fallback erfordert einen nachweislich nicht registrierten Empfänger und Ihre Freigabe.
OriginalPartnerHint|History is grouped by the original customer or supplier identifier. Test sending still goes exclusively to your company.|Historique par identifiant d’origine. Les envois de test restent destinés uniquement à votre entreprise.|Die Historie verwendet die ursprüngliche Kunden- oder Lieferantenkennung. Testsendungen gehen weiterhin ausschließlich an Ihre Firma.
SavePolicy|Save delivery policy|Enregistrer la règle|Versandregel speichern
NewBatch|Clear current batch|Vider le lot actuel|Aktuellen Stapel leeren
TestEmail|Send test email|Envoyer un e-mail de test|Test-E-Mail senden
TestEmailHint|Sends a diagnostic without invoice attachments through the worker to the saved company test mailbox, including in Live. Mail-server acceptance does not prove inbox delivery.|Envoie un diagnostic sans facture par le service vers la boîte de test enregistrée, même en production. L’acceptation SMTP ne prouve pas la réception.|Sendet eine Diagnose ohne Rechnungsanhänge über den Hintergrunddienst an das gespeicherte Firmentestpostfach, auch in Live. SMTP-Annahme bestätigt keinen Posteingang.
SaveBeforeTest|Save settings before testing.|Enregistrez les paramètres avant le test.|Vor dem Test die Einstellungen speichern.
ConfirmNewTest|The previous test may already have been sent. Send a new diagnostic message?|Le test précédent a pu être envoyé. Envoyer un nouveau message ?|Der vorherige Test könnte bereits gesendet worden sein. Eine neue Diagnose senden?
DiagnosticRefreshError|Status could not be refreshed. The worker may still be processing the test.|Statut indisponible. Le service poursuit peut-être le test.|Status konnte nicht aktualisiert werden. Der Hintergrunddienst könnte den Test noch ausführen.
Diagnostic.Queued|Email test queued|Test d’e-mail en attente|E-Mail-Test vorgemerkt
Diagnostic.Connecting|Connecting and negotiating TLS…|Connexion et négociation TLS…|Verbindung und TLS werden aufgebaut…
Diagnostic.Authenticating|Authenticating…|Authentification…|Anmeldung wird geprüft…
Diagnostic.Sending|Submitting test message…|Transmission du message…|Testnachricht wird übermittelt…
Diagnostic.Accepted|Accepted by mail server|Accepté par le serveur de messagerie|Vom Mailserver angenommen
Diagnostic.Failed|Email test failed|Échec du test d’e-mail|E-Mail-Test fehlgeschlagen
Diagnostic.OutcomeUnknown|Outcome unknown — check the company test mailbox|Résultat inconnu — vérifiez la boîte de test|Ergebnis unbekannt — Firmentestpostfach prüfen
SmtpOutcomeUnknown|Submission may have occurred. No automatic resend will take place.|L’envoi a pu aboutir. Aucun renvoi automatique.|Die Übermittlung könnte erfolgt sein. Es erfolgt kein automatischer Neuversand.
SmtpConnectionFailed|Could not establish the configured SMTP/TLS connection. Check host, port and certificate.|Connexion SMTP/TLS impossible. Vérifiez serveur, port et certificat.|SMTP/TLS-Verbindung fehlgeschlagen. Server, Port und Zertifikat prüfen.
SmtpAuthenticationFailed|SMTP authentication failed. Check the saved credentials.|Authentification SMTP échouée. Vérifiez les identifiants.|SMTP-Anmeldung fehlgeschlagen. Gespeicherte Zugangsdaten prüfen.
SmtpNotConfigured|Configure the email server first.|Configurez le serveur de messagerie.|Zuerst den E-Mail-Server konfigurieren.
SmtpInvalidPort|Enter a valid SMTP port.|Saisissez un port SMTP valide.|Gültigen SMTP-Port eingeben.
Event.Email blocked by policy|Email blocked by delivery policy|E-mail bloqué par la règle|E-Mail durch Versandregel gesperrt
PendingCount|Pending|En attente|Ausstehend
PartnerResultsCount|{0}–{1} of {2} partners|{0}–{1} sur {2} partenaires|{0}–{1} von {2} Geschäftspartnern
SmtpSubmissionRejected|The mail server rejected submission. Check its relay and recipient rules.|Le serveur a refusé le message. Vérifiez les règles de relais et de destinataire.|Der Mailserver hat die Übermittlung abgelehnt. Relay- und Empfängerregeln prüfen.
EnvironmentChanged|The active environment changed. The current batch and settings views were refreshed; archived documents remain in their original environment.|L’environnement actif a changé. Le lot actuel et les paramètres ont été actualisés ; les archives conservent leur environnement.|Die aktive Umgebung wurde geändert. Aktueller Stapel und Einstellungen wurden zurückgesetzt; archivierte Dokumente bleiben in ihrer ursprünglichen Umgebung.
Logs|Logs|Journaux|Logs
Subtitle.Logs|Errors, processing jobs and worker diagnostics.|Erreurs, tâches et diagnostic du service.|Fehler, Verarbeitungsaufträge und Dienstdiagnose.
LogSearch|Search document, job type or error|Rechercher document, tâche ou erreur|Dokument, Auftragsart oder Fehler suchen
LogProblems|Warnings and errors|Avertissements et erreurs|Warnungen und Fehler
LogAllLevels|All log levels|Tous les niveaux|Alle Protokollstufen
Log.Error|Error|Erreur|Fehler
Log.Warning|Warning|Avertissement|Warnung
Log.Information|Information|Information|Information
JobActive|Open jobs|Tâches ouvertes|Offene Aufträge
Job.Ready|Queued|En attente|Vorgemerkt
Job.Running|Processing|En cours|In Bearbeitung
Job.Retrying|Retry scheduled|Nouvelle tentative prévue|Wiederholung geplant
Job.Failed|Failed|En échec|Fehlgeschlagen
Job.Done|Completed|Terminé|Abgeschlossen
JobKind.Validate|Validation|Validation|Validierung
JobKind.Send|Peppol sending|Envoi Peppol|Peppol-Versand
JobKind.Email|Email sending|Envoi e-mail|E-Mail-Versand
JobKind.Webhook|Webhook processing|Traitement webhook|Webhook-Verarbeitung
JobKind.SmtpTest|Email diagnostic|Diagnostic e-mail|E-Mail-Diagnose
ExportLogs|Export logs|Exporter les journaux|Logs exportieren
LogDetails|Selected entry details|Détails de l’entrée|Details zum ausgewählten Eintrag
RetryProcessing|Retry failed processing|Relancer le traitement|Fehlgeschlagene Verarbeitung wiederholen
LogLevel|Level|Niveau|Stufe
LogComponent|Component|Composant|Komponente
NextAttempt|Next attempt / queue time|Prochaine tentative / mise en attente|Nächster Versuch / Vormerkung
StartedAt|Processing started|Début du traitement|Verarbeitung gestartet
LogEntries|Log entries|Entrées du journal|Protokolleinträge
ProcessingJobs|Processing jobs|Tâches de traitement|Verarbeitungsaufträge
NoProcessingJobs|No matching open jobs. Select All statuses to include completed jobs.|Aucune tâche ouverte. Choisissez Tous les statuts pour inclure les tâches terminées.|Keine passenden offenen Aufträge. Alle Status zeigt auch abgeschlossene Aufträge.
NoLogEntries|No matching log entries in this date range.|Aucune entrée correspondante dans cette période.|Keine passenden Protokolleinträge in diesem Zeitraum.
LogResults|{0}–{1} of {2} entries|{0}–{1} sur {2} entrées|{0}–{1} von {2} Einträgen
WorkerHeartbeatRecent|Worker heartbeat is recent|Signal du service récent|Aktuelles Lebenszeichen des Hintergrunddienstes
WorkerHeartbeatMissing|Worker heartbeat is missing or older than five minutes|Signal du service absent ou ancien|Lebenszeichen des Hintergrunddienstes fehlt oder ist älter als fünf Minuten
WorkerPhase.Claiming|Claiming the next job|Sélection de la tâche suivante|Nächster Auftrag wird abgerufen
WorkerPhase.Idle|Waiting for jobs|En attente de tâches|Wartet auf Aufträge
WorkerPhase.Processing|Processing a job|Traitement en cours|Auftrag wird verarbeitet
WorkerPhase.Retrying|A job failed; retry information is below|Échec d’une tâche ; voir la nouvelle tentative ci-dessous|Ein Auftrag ist fehlgeschlagen; Wiederholungsdetails stehen unten
WorkerPhase.Error|Worker loop error — see details|Erreur du service — voir les détails|Fehler im Hintergrunddienst — Details prüfen
ValidatorMissing|The worker cannot find its Java runtime or validator JAR. Check the complete Worker deployment.|Java ou le validateur est introuvable. Vérifiez le déploiement complet du service.|Der Hintergrunddienst findet Java oder die Validator-JAR nicht. Vollständige Worker-Installation prüfen.
WorkerDiagnosticsUnavailable|Detailed worker diagnostics are unavailable. Update/restart the worker; existing job errors remain visible below.|Diagnostic détaillé indisponible. Mettez à jour/redémarrez le service ; les erreurs restent visibles ci-dessous.|Detaillierte Dienstdiagnose fehlt. Worker aktualisieren/neustarten; vorhandene Auftragsfehler bleiben unten sichtbar.
LogStorageUnavailable|Operational log storage is unavailable. Check the shared archive permissions and server event logs.|Stockage des journaux indisponible. Vérifiez les droits et les événements du serveur.|Protokollspeicher nicht verfügbar. Berechtigungen des gemeinsamen Archivs und Windows-Ereignisanzeige prüfen.
DocumentLogFilter|Filtered to document:|Filtré sur le document :|Gefiltert nach Dokument:
SelectLogHint|Select an entry or job to read its details. Log dates apply to the Log entries tab.|Sélectionnez une entrée ou une tâche. Les dates concernent l’onglet des journaux.|Eintrag oder Auftrag auswählen, um Details zu lesen. Datumsfilter gelten für Protokolleinträge.
LogDateRange|Choose a valid log date range of up to 31 days.|Choisissez une période valide de 31 jours maximum.|Gültigen Protokollzeitraum von höchstens 31 Tagen auswählen.
ValidationQueued|Waiting for the background worker|En attente du service|Wartet auf Hintergrunddienst
ValidationRunning|Validation is running|Validation en cours|Validierung läuft
ValidationRetry|Validation delayed — retry scheduled; ask an administrator to check Logs|Validation retardée — nouvelle tentative prévue ; consultez les journaux avec un administrateur|Validierung verzögert — Wiederholung geplant; Administrator soll Logs prüfen
ValidationMissingJob|No active validation job — administrator review required|Aucune tâche de validation — vérification requise|Kein aktiver Validierungsauftrag — Administrator muss prüfen
JobFailed|Processing job failed|Échec d’une tâche de traitement|Verarbeitungsauftrag fehlgeschlagen
JobStarted|Processing started|Traitement démarré|Verarbeitung gestartet
JobCompleted|Processing completed|Traitement terminé|Verarbeitung abgeschlossen
ValidationBlocked|Validation requires attention|Validation à vérifier|Validierung muss geprüft werden
ValidationCompleted|Validation completed|Validation terminée|Validierung abgeschlossen
WorkerLoopFailed|Worker could not retrieve or process jobs|Le service ne peut pas traiter les tâches|Hintergrunddienst konnte Aufträge nicht abrufen oder verarbeiten
RuntimeError|Application error|Erreur d’application|Anwendungsfehler
RuntimeWarning|Application warning|Avertissement de l’application|Anwendungswarnung
SwitchStandardView|Standard user view|Vue utilisateur standard|Standardbenutzer-Ansicht
SwitchAdminView|Return to administrator view|Revenir à la vue administrateur|Zur Administrator-Ansicht
StandardViewActive|Standard user view (admin)|Vue utilisateur (admin)|Standardansicht (Admin)
StandardViewHint|Interface preview only. Your Windows identity and server permissions remain unchanged.|Aperçu de l’interface. Votre identité Windows et vos droits serveur restent identiques.|Vorschau der Oberfläche. Windows-Identität und Serverrechte bleiben unverändert.
RenderingNotice|Readable view of the archived UBL. The original XML remains the electronic document.|Vue lisible du fichier UBL archivé. Le XML original reste le document électronique.|Lesbare Ansicht der archivierten UBL. Das Original-XML bleibt das elektronische Dokument.
TestOriginalNotice|Test: these are the original invoice details. The transmitted test copy is archived separately.|Test : données de la facture originale. La copie transmise est archivée séparément.|Test: Angezeigt werden die Originaldaten. Die versendete Testkopie wird separat archiviert.
InvoiceData|Invoice details and references|Données et références|Rechnungsdaten und Referenzen
Invoice|Invoice|Facture|Rechnung
CreditNote|Credit note|Note de crédit|Gutschrift
BuyerReference|Buyer reference|Référence acheteur|Käuferreferenz
OrderReference|Purchase order|Commande|Bestellreferenz
IssueDate|Issue date|Date d’émission|Rechnungsdatum
DueDate|Due date|Date d’échéance|Fällig am
VatNumber|VAT number|Numéro de TVA|USt-IdNr.
InvoiceLines|Line items|Lignes de facture|Rechnungspositionen
LineNumber|Line|Ligne|Pos.
Description|Description|Description|Beschreibung
Quantity|Quantity|Quantité|Menge
Unit|Unit|Unité|Einheit
UnitPrice|Unit price|Prix unitaire|Einzelpreis
NetAmount|Net amount|Montant net|Nettobetrag
VatRate|VAT %|TVA %|MwSt. %
InvoiceTotals|Totals|Totaux|Beträge
LineExtensionAmount|Line subtotal|Total des lignes|Positionssumme
AllowanceTotalAmount|Discounts|Remises|Nachlässe
ChargeTotalAmount|Charges|Frais|Zuschläge
TaxExclusiveAmount|Total excl. VAT|Total HT|Summe netto
TaxAmount|VAT amount|Montant TVA|Mehrwertsteuer
TaxBreakdown|VAT breakdown|Ventilation TVA|Steueraufteilung
TaxInclusiveAmount|Total incl. VAT|Total TTC|Summe brutto
PrepaidAmount|Already paid|Déjà payé|Bereits bezahlt
PayableRoundingAmount|Rounding|Arrondi|Rundung
PayableAmount|Amount due|Montant à payer|Zahlbetrag
Payment|Payment details|Paiement|Zahlungsdaten
PaymentMeansCode|Payment method code|Code du moyen de paiement|Zahlungsart-Code
PaymentID|Payment reference|Référence de paiement|Zahlungsreferenz
Account|Account / IBAN|Compte / IBAN|Konto / IBAN
AccountName|Account holder|Titulaire du compte|Kontoinhaber
Bank|Bank / BIC|Banque / BIC|Bank / BIC
PaymentTerms|Payment terms|Conditions de paiement|Zahlungsbedingungen
Notes|Notes|Notes|Hinweise
ContractDocumentReference|Contract reference|Référence du contrat|Vertragsreferenz
DespatchDocumentReference|Despatch reference|Référence d’expédition|Lieferscheinreferenz
ReceiptDocumentReference|Receipt reference|Référence de réception|Wareneingangsreferenz
ProjectReference|Project reference|Référence du projet|Projektreferenz
BillingReference|Previous invoice|Facture précédente|Vorherige Rechnung
TechnicalDetails|Technical details / original evidence|Détails techniques / preuve originale|Technische Details / Originalnachweis
FileName|Filename|Nom du fichier|Dateiname
FileKind|File type|Type de fichier|Dateityp
FileSize|Size (bytes)|Taille (octets)|Größe (Bytes)
DownloadXml|Download original XML|Télécharger le XML original|Original-XML herunterladen
DownloadDocument|Download|Télécharger|Herunterladen
MoreDocumentActions|More|Plus|Mehr
DownloadNewPdfHint|Generate or download the formatted PDF in your language. Previous PDF evidence is retained.|Générer ou télécharger le PDF mis en page dans votre langue. Les anciennes versions sont conservées.|Formatierte PDF in Ihrer Sprache erstellen oder herunterladen. Bisherige PDF-Nachweise bleiben erhalten.
AdminViewToggle|Administrator view|Vue administrateur|Administrator-Ansicht
NightMode|Night mode|Mode nuit|Nachtmodus
NightModeHint|Change appearance for your Windows account. Your current page and unsaved changes stay open.|Change l’apparence pour votre compte Windows. La page et les modifications non enregistrées restent ouvertes.|Darstellung für Ihr Windows-Konto ändern. Die aktuelle Seite und ungespeicherte Änderungen bleiben geöffnet.
InboxNotificationSettings|New inbox document notifications|Notifications de nouveaux documents|Benachrichtigungen bei neuen Dokumenten
InboxNotificationSettingsHint|Live sends one notification per received document to the address below. Test uses the company test mailbox.|En mode réel, chaque document reçu déclenche une notification à l’adresse ci-dessous. Le mode Test utilise la boîte de test de l’entreprise.|Im Live-Betrieb geht pro empfangenem Dokument eine Benachrichtigung an die Adresse unten. Im Test wird das Firmentestpostfach verwendet.
Notifications.InboxEnabled|Email notifications enabled|Notifications par e-mail activées|E-Mail-Benachrichtigungen aktiv
Notifications.Recipient|Inbox notification email (Live)|Adresse de notification (mode réel)|Benachrichtigungsadresse für den Posteingang (Live)
InboxNotificationInvalidRecipient|Enter one valid email address for inbox notifications.|Saisissez une seule adresse e-mail valide pour les notifications.|Geben Sie eine gültige E-Mail-Adresse für Posteingangsbenachrichtigungen ein.
Notifications.Language|Notification language|Langue des notifications|Sprache der Benachrichtigungen
JobKind.NotifyInbox|Inbox email notification|Notification du document reçu|Posteingangsbenachrichtigung
InboxNotificationDirectoryWarning|Some AD members cannot receive notifications|Certains membres AD ne peuvent pas être notifiés|Einige AD-Mitglieder können nicht benachrichtigt werden
InboxNotificationFailed|Inbox email could not be submitted|Échec d’envoi de la notification|Posteingangsbenachrichtigung konnte nicht gesendet werden
InboxNotificationOutcomeUnknown|Inbox email outcome unknown; automatic resend blocked|Résultat inconnu ; renvoi automatique bloqué|Ergebnis der Benachrichtigung unbekannt; automatischer Neuversand gesperrt
PendingDeliveryExplanation|Digiteal accepted the submission, but no final delivery result has been matched. Do not resend automatically. Review Logs and the provider IDs in the evidence.|L’envoi a été accepté, mais aucun résultat final n’a été associé. Ne renvoyez pas automatiquement. Consultez les journaux et les identifiants du prestataire.|Digiteal hat die Übermittlung angenommen, aber ein endgültiges Zustellergebnis wurde noch nicht zugeordnet. Nicht automatisch erneut senden. Logs und Anbieter-IDs in den Nachweisen prüfen.
DownloadTransmittedXml|Download transmitted XML|Télécharger le XML transmis|Versand-XML herunterladen
DownloadPdf|Download PDF…|Télécharger le PDF…|PDF herunterladen…
DownloadAttachedPdf|Download attached PDF|Télécharger le PDF joint|Angehängte PDF herunterladen
DownloadRenderedPdf|Download PDF rendering|Télécharger le rendu PDF|PDF-Darstellung herunterladen
DownloadOriginalHint|Exact archived original XML. Incoming files are the extracted UBL; the original envelope remains in Archived files.|XML original archivé. Pour les documents reçus : UBL extrait ; l’enveloppe reste dans les fichiers archivés.|Archiviertes Original-XML. Bei empfangenen Dokumenten: extrahierte UBL; der Originalumschlag bleibt unter Archivierte Dateien.
DownloadTransmittedHint|Exact archived transmission XML, including the redirected recipient in Test. Availability does not confirm delivery.|XML archivé pour transmission, avec destinataire redirigé en Test. Sa présence ne confirme pas la livraison.|Exakte archivierte Versandfassung, in Test mit umgeleitetem Empfänger. Verfügbarkeit bestätigt keine Zustellung.
DownloadPdfHint|Choose an attached PDF or a readable rendering of the UBL. A rendering is not an original supplier PDF.|Choisissez le PDF joint ou le rendu lisible de l’UBL. Un rendu n’est pas le PDF original du fournisseur.|Angehängte PDF oder lesbare UBL-Darstellung auswählen. Eine Darstellung ist keine Original-PDF des Lieferanten.
DownloadPdfUnavailable|No PDF is archived yet. Outgoing renderings become available during document preparation.|Aucun PDF archivé. Le rendu sortant sera disponible après préparation du document.|Noch keine PDF archiviert. Bei ausgehenden Dokumenten entsteht die Darstellung während der Dokumentvorbereitung.
PreviewUnavailable|Structured preview unavailable|Aperçu structuré indisponible|Strukturierte Vorschau nicht verfügbar
NoPreview|Open the original file in Archived files.|Ouvrez le fichier original dans les archives.|Originaldatei unter Archivierte Dateien öffnen.
NoValidation|No validation report is available yet.|Aucun rapport de validation disponible.|Noch kein Validierungsbericht vorhanden.
ValidationUnparsed|This report could not be formatted. The original report is available below.|Ce rapport ne peut pas être mis en forme. L’original est disponible ci-dessous.|Dieser Bericht konnte nicht formatiert werden. Der Originalbericht steht unten zur Verfügung.
ValidationOriginal|Original upload|Fichier original|Originaldatei
ValidationTestCopy|Transmitted test copy|Copie de test transmise|Versendete Testkopie
ValidationRun|Validation result|Résultat de validation|Validierungsergebnis
RuleVersion|Validation rules|Règles de validation|Validierungsregeln
NoHistory|No history entries yet.|Aucun événement pour le moment.|Noch keine Verlaufseinträge.
LinkArchived|Link retained in original evidence|Lien conservé dans la preuve originale|Link im Originalnachweis gespeichert
History.Imported|Document imported|Document importé|Dokument importiert
History.Duplicate import|Duplicate upload detected|Import en double détecté|Doppelter Import erkannt
History.Validation completed|Validation completed|Validation terminée|Validierung abgeschlossen
History.Revalidation requested|Revalidation requested|Nouvelle validation demandée|Erneute Validierung angefordert
History.Document received|Document received|Document reçu|Dokument empfangen
History.Delivery confirmed|Delivery confirmed|Transmission confirmée|Zustellung bestätigt
History.Recipient lookup|Recipient checked|Destinataire vérifié|Empfänger geprüft
History.Delivery notification|Provider notification|Notification du prestataire|Anbieterbenachrichtigung
History.Submission started|Submission started|Envoi démarré|Übermittlung gestartet
History.PDF rendering generated|PDF rendering generated|Rendu PDF créé|PDF-Darstellung erstellt
History.PDF rendering requested|PDF rendering requested|Rendu PDF demandé|PDF-Darstellung angefordert
History.Inbox notifications queued|Inbox notifications queued|Notifications mises en attente|Posteingangsbenachrichtigungen vorgemerkt
History.Inbox notification accepted by mail server|Inbox notification accepted by mail server|Notification acceptée par le serveur mail|Posteingangsbenachrichtigung vom Mailserver angenommen
ServiceStarted|Service started|Service démarré|Dienst gestartet
RequestRejected|Request rejected|Demande refusée|Anfrage abgelehnt
Event.Validation processing failed|Validation processing failed|Échec du traitement de validation|Validierungsverarbeitung fehlgeschlagen
ArchiveMismatch|The IIS application and the worker use different archive folders.|L’application IIS et le service utilisent des archives différentes.|IIS-Anwendung und Hintergrunddienst verwenden unterschiedliche Archivordner.
ApiInternalError|The server could not complete this request. Ask an administrator to look up the reference in Logs.|Le serveur n’a pas pu terminer la demande. Recherchez la référence dans les journaux.|Der Server konnte die Anfrage nicht abschließen. Die Referenz in Logs nachschlagen.
SmtpTestDatabaseMissing|The email-test database table is missing. Apply the Peppol database migration on the IIS database.|La table des tests e-mail est absente. Appliquez la migration à la base IIS.|Die Datenbanktabelle für E-Mail-Tests fehlt. Peppol-Migration auf der IIS-Datenbank ausführen.
SmtpTestDatabasePermission|The IIS service account lacks SQL permissions for email diagnostics. Check its access to EmailTests.|Le compte IIS n’a pas les droits SQL de diagnostic. Vérifiez ses droits sur EmailTests.|Dem IIS-Konto fehlen SQL-Rechte für den E-Mail-Test. Zugriff auf EmailTests prüfen.
SmtpSecretUnreadable|The stored SMTP password cannot be read on this server. Re-enter and save it.|Le mot de passe SMTP enregistré est illisible sur ce serveur. Saisissez-le et enregistrez-le à nouveau.|Das gespeicherte SMTP-Passwort ist auf diesem Server nicht lesbar. Erneut eingeben und speichern.
SmtpInvalidSender|Enter a valid SMTP sender address.|Saisissez une adresse d’expéditeur valide.|Gültige Absenderadresse eingeben.
SmtpDiagnosticFailed|Email diagnostic failed|Diagnostic e-mail échoué|E-Mail-Diagnose fehlgeschlagen
DigitealTestButton|Check Test API access|Vérifier l’accès API de test|Test-API-Zugang prüfen
DigitealTestPasswordSaved|A password is configured. The field stays blank for security.|Un mot de passe est configuré. Le champ reste vide par sécurité.|Ein Passwort ist hinterlegt. Das Feld bleibt aus Sicherheitsgründen leer.
DigitealTestPasswordNotSaved|No Test API password is configured.|Aucun mot de passe API de test n’est configuré.|Kein Test-API-Passwort hinterlegt.
DigitealTestAccepted|Test credentials accepted for listing registered participants. This does not confirm a recipient can receive invoices.|Identifiants de test acceptés pour la liste des participants. La réception de factures par le destinataire reste à vérifier.|Test-Zugangsdaten für die Teilnehmerliste akzeptiert. Ob ein Empfänger Rechnungen annehmen kann, ist damit noch nicht bestätigt.
DigitealTestUnauthorized|Digiteal rejected the saved Test credentials. Verify the sandbox username and password.|Digiteal a refusé les identifiants de test. Vérifiez le nom d’utilisateur et le mot de passe du bac à sable.|Digiteal hat die gespeicherten Test-Zugangsdaten abgelehnt. Benutzername und Passwort für die Testumgebung prüfen.
DigitealTestForbidden|Digiteal refused access to the Test participant list. Check the sandbox Peppol permissions.|Accès à la liste des participants de test refusé. Vérifiez les droits Peppol du compte.|Digiteal hat den Zugriff auf die Test-Teilnehmerliste verweigert. Peppol-Berechtigungen des Testkontos prüfen.
DigitealTestCredentialsMissing|Save the Test API username and password first.|Enregistrez d’abord les identifiants API de test.|Zuerst Test-API-Benutzer und Passwort speichern.
DigitealTestSecretUnreadable|The stored Test API password could not be read. Re-enter and save it on this server.|Le mot de passe enregistré est illisible. Saisissez-le à nouveau sur ce serveur.|Das gespeicherte Test-API-Passwort konnte nicht gelesen werden. Erneut eingeben und auf diesem Server speichern.
DigitealTestRateLimited|Digiteal is limiting requests. Try again later.|Digiteal limite les requêtes. Réessayez plus tard.|Digiteal begrenzt Anfragen. Später erneut versuchen.
DigitealTestUnavailable|Digiteal Test could not be reached or returned a server error.|Digiteal Test est inaccessible ou a renvoyé une erreur serveur.|Digiteal Test war nicht erreichbar oder hat einen Serverfehler gemeldet.
DigitealTestTimeout|Digiteal Test did not answer within 15 seconds.|Digiteal Test n’a pas répondu dans les 15 secondes.|Digiteal Test hat nicht innerhalb von 15 Sekunden geantwortet.
DigitealTestRedirect|Digiteal redirected the request. The redirect was blocked.|Digiteal a redirigé la requête. La redirection a été bloquée.|Digiteal hat die Anfrage umgeleitet. Die Umleitung wurde blockiert.
DigitealTestInconclusive|Digiteal returned an inconclusive result. Access is not confirmed.|Digiteal a renvoyé un résultat non concluant. L’accès n’est pas confirmé.|Digiteal hat kein eindeutiges Ergebnis geliefert. Der Zugang ist nicht bestätigt.
DigitealLookupUnauthorized|Digiteal rejected the API credentials (HTTP 401). Check the settings for this environment. Email fallback is unavailable.|Digiteal a refusé les identifiants API (HTTP 401). Vérifiez les paramètres de cet environnement. L’e-mail de secours est indisponible.|Digiteal hat die API-Zugangsdaten abgelehnt (HTTP 401). Einstellungen dieser Umgebung prüfen. E-Mail-Fallback ist nicht verfügbar.
DigitealLookupForbidden|Digiteal refused the recipient lookup (HTTP 403). Check the API account’s permissions. Email fallback is unavailable.|Digiteal a refusé la recherche (HTTP 403). Vérifiez les droits du compte API. L’e-mail de secours est indisponible.|Digiteal hat die Empfängerprüfung verweigert (HTTP 403). Berechtigungen des API-Kontos prüfen. E-Mail-Fallback ist nicht verfügbar.
DigitealLookupNotFound|Digiteal returned HTTP 404: the participant is not registered or its directory is unavailable. Email fallback remains blocked.|Digiteal a renvoyé HTTP 404 : le participant n’est pas inscrit ou son annuaire est indisponible. L’envoi par e-mail reste bloqué.|Digiteal meldet HTTP 404: Der Teilnehmer ist nicht registriert oder sein Verzeichnis ist nicht erreichbar. E-Mail-Fallback bleibt gesperrt.
ArchivedPartners|Archived partners|Partenaires archivés|Archivierte Geschäftspartner
DirectoryTitle|Peppol directory|Annuaire Peppol|Peppol-Verzeichnis
DirectoryHint|Search the public Peppol directory independently of the app's delivery environment. Public listings concern production; the Test directory is separate from Digiteal's sandbox. Listings may be incomplete. Sending still requires a recipient check through Digiteal.|Recherchez dans l’annuaire public indépendamment de l’environnement d’envoi. L’annuaire public concerne la production. L’annuaire Test est distinct du bac à sable Digiteal. Les listes peuvent être incomplètes. L’envoi exige toujours une vérification du destinataire via Digiteal.|Suche im öffentlichen Peppol-Verzeichnis unabhängig von der Versandumgebung. Öffentliche Einträge betreffen das Produktivnetz. Das Testverzeichnis ist von Digiteals Testsystem getrennt. Einträge können unvollständig sein. Vor dem Versand bleibt die Empfängerprüfung über Digiteal erforderlich.
DirectoryCompany|Company name|Nom de l’entreprise|Firmenname
DirectoryCountry|Country (ISO)|Pays (ISO)|Land (ISO)
DirectorySource|Directory source|Source de l’annuaire|Verzeichnisquelle
DirectoryPublic|Public directory · Production|Annuaire public · Production|Öffentliches Verzeichnis · Produktiv
DirectoryTest|Peppol Test directory|Annuaire Peppol Test|Peppol-Testverzeichnis
DirectorySearch|Search directory|Rechercher|Verzeichnis durchsuchen
DirectoryStart|Enter a company name (at least 3 characters), a complete Peppol identifier or a two-letter country code, then search.|Saisissez un nom (3 caractères minimum), un identifiant Peppol complet ou un code pays à deux lettres, puis lancez la recherche.|Firmennamen (mindestens 3 Zeichen), vollständige Peppol-ID oder zweistelligen Ländercode eingeben und Suche starten.
DirectoryEmpty|No directory listings match these filters. This does not establish that a recipient is absent from Peppol.|Aucune entrée ne correspond aux filtres. Cela ne prouve pas l’absence du destinataire sur Peppol.|Keine Verzeichniseinträge für diese Filter. Daraus lässt sich keine fehlende Peppol-Registrierung ableiten.
DirectoryInvalid|Enter a name of at least 3 characters, an identifier such as 9938:LU00000101, or a two-letter country code. Narrow the search to the first 1,000 results.|Saisissez un nom d’au moins 3 caractères, un identifiant tel que 9938:LU00000101 ou un code pays à deux lettres. Limitez la recherche aux 1 000 premiers résultats.|Namen mit mindestens 3 Zeichen, eine ID wie 9938:LU00000101 oder zweistelligen Ländercode eingeben. Suche auf die ersten 1.000 Treffer eingrenzen.
DirectoryInvalidResponse|The directory returned an unreadable response. Try again later.|La réponse de l’annuaire est illisible. Réessayez plus tard.|Das Verzeichnis hat eine unlesbare Antwort geliefert. Später erneut versuchen.
DirectoryRateLimited|The directory is limiting requests. Wait a moment before searching again.|L’annuaire limite les requêtes. Patientez avant de réessayer.|Das Verzeichnis begrenzt Anfragen. Vor der nächsten Suche kurz warten.
DirectoryHttpError|Directory unavailable (HTTP {0}). Try again later.|Annuaire indisponible (HTTP {0}). Réessayez plus tard.|Verzeichnis nicht verfügbar (HTTP {0}). Später erneut versuchen.
DirectoryTimeout|The directory did not answer within 15 seconds. Check your connection and try again.|L’annuaire n’a pas répondu sous 15 secondes. Vérifiez la connexion et réessayez.|Das Verzeichnis hat nicht innerhalb von 15 Sekunden geantwortet. Verbindung prüfen und erneut versuchen.
DirectorySearching|Searching the selected Peppol directory…|Recherche dans l’annuaire Peppol sélectionné…|Ausgewähltes Peppol-Verzeichnis wird durchsucht…
DirectoryCancelled|Search cancelled. Start a new search to refresh the results.|Recherche annulée. Relancez la recherche pour actualiser les résultats.|Suche abgebrochen. Neue Suche starten, um Ergebnisse zu aktualisieren.
DirectoryBrowser|Open in browser|Ouvrir dans le navigateur|Im Browser öffnen
DirectoryCopy|Copy Peppol ID|Copier l’identifiant Peppol|Peppol-ID kopieren
DirectoryCopied|Peppol identifier copied.|Identifiant Peppol copié.|Peppol-ID kopiert.
DirectoryActionError|The action could not be completed. Try again.|L’action a échoué. Réessayez.|Aktion konnte nicht ausgeführt werden. Erneut versuchen.
DirectoryDetails|Selected directory entry|Entrée sélectionnée|Ausgewählter Verzeichniseintrag
DirectoryLocation|Location|Localité|Ort
DirectoryDocumentTypes|Document types listed in the directory|Types de documents répertoriés|Im Verzeichnis aufgeführte Dokumenttypen
DirectoryResults|{0}–{1} of {2} directory entries|{0}–{1} sur {2} entrées|{0}–{1} von {2} Verzeichniseinträgen
DirectoryLimit|Only the first 1,000 entries are accessible. Refine the filters.|Seules les 1 000 premières entrées sont accessibles. Affinez les filtres.|Nur die ersten 1.000 Treffer sind abrufbar. Filter eingrenzen.
CompanyManagementHint|Save the company details, check registration, then register or update the Digiteal participant. Registration enables invoices, credit notes, Invoice Responses and MLR reception. Postal addresses remain local; the provider actions submit the company name, country, website and contact details.|Enregistrez les données, vérifiez l’inscription, puis inscrivez ou actualisez le participant Digiteal. La réception inclut factures, notes de crédit, réponses et MLR. L’adresse postale reste locale. Les actions transmettent le nom, le pays, le site et le contact.|Firmendaten speichern, Registrierung prüfen und anschließend den Digiteal-Teilnehmer registrieren oder aktualisieren. Der Empfang umfasst Rechnungen, Gutschriften, Rechnungsantworten und MLR. Postanschriften bleiben lokal. Anbieteraktionen übertragen Namen, Land, Website und Kontaktdaten.
Company.CountryCode|Country code (e.g. LU)|Code pays (p. ex. LU)|Ländercode (z. B. LU)
Company.ContactFirstName|Contact first name|Prénom du contact|Vorname der Kontaktperson
Company.ContactLastName|Contact last name|Nom du contact|Nachname der Kontaktperson
Company.ContactEmail|Contact email|E-mail du contact|E-Mail der Kontaktperson
Company.ContactPhone|Contact phone|Téléphone du contact|Telefon der Kontaktperson
Company.ContactLanguage|Contact language|Langue du contact|Sprache der Kontaktperson
Company.Website|Company website (optional)|Site web (facultatif)|Firmenwebsite (optional)
Company.AdditionalInfo|Additional company information (optional)|Informations complémentaires (facultatif)|Weitere Firmeninformationen (optional)
CheckCompany|Check registration|Vérifier l’inscription|Registrierung prüfen
RegisterCompany|Register company|Inscrire l’entreprise|Firma registrieren
UpdateCompany|Update details at Digiteal|Actualiser les données chez Digiteal|Firmendaten bei Digiteal aktualisieren
CompanyCheckFirst|Save any changes, then check the company's registration in the selected environment.|Enregistrez les modifications puis vérifiez l’inscription dans l’environnement sélectionné.|Änderungen speichern und Firmenregistrierung in der ausgewählten Umgebung prüfen.
CompanySaveFirst|Save changes before checking or submitting provider configuration.|Enregistrez les modifications avant de vérifier ou transmettre la configuration.|Änderungen vor der Prüfung oder Übertragung an den Anbieter speichern.
CompanyRegistered|Company registered under this API account|Entreprise inscrite sous ce compte API|Firma unter diesem API-Konto registriert
CompanyNotRegistered|Company is not registered under this API account|Entreprise non inscrite sous ce compte API|Firma unter diesem API-Konto nicht registriert
CompanyAccessDenied|Check the API credentials and integrator permissions for this environment.|Vérifiez les identifiants API et les droits d’intégrateur de cet environnement.|API-Zugangsdaten und Integratorberechtigungen dieser Umgebung prüfen.
CompanyCheckFailed|Registration could not be checked. Review API access and try again.|Vérification impossible. Vérifiez l’accès API et réessayez.|Registrierung konnte nicht geprüft werden. API-Zugang prüfen und erneut versuchen.
CompanyProfileIncomplete|Complete the company name, country, contact name, valid email, phone and contact language before submitting.|Complétez le nom, le pays, le contact, un e-mail valide, le téléphone et la langue.|Vor der Übertragung Firmenname, Land, Kontaktname, gültige E-Mail, Telefon und Kontaktsprache ergänzen.
CompanyIdentifierInvalid|Enter a valid Peppol identifier, such as 9938:LU00000101.|Saisissez un identifiant Peppol valide, tel que 9938:LU00000101.|Gültige Peppol-Kennung wie 9938:LU00000101 eingeben.
CompanyTestIdentifierRequired|The company identifier must match the configured test participant.|L’identifiant de l’entreprise doit correspondre au participant de test configuré.|Die Firmenkennung muss mit der eingerichteten Testkennung übereinstimmen.
CompanyWebsiteInvalid|Enter a complete HTTP or HTTPS website address.|Saisissez une adresse web HTTP ou HTTPS complète.|Vollständige Website-Adresse mit HTTP oder HTTPS eingeben.
CompanyConfirmationRequired|Confirm the company action before submitting.|Confirmez l’action avant l’envoi.|Firmenaktion vor der Übertragung bestätigen.
CompanyRequestConflict|This request identifier belongs to a different action. Refresh the settings.|Cet identifiant appartient à une autre action. Actualisez les paramètres.|Diese Anfragekennung gehört zu einer anderen Aktion. Einstellungen aktualisieren.
CompanySettingsChanged|Company settings changed. Save and check registration again.|Les données ont changé. Enregistrez puis vérifiez à nouveau l’inscription.|Firmeneinstellungen wurden geändert. Speichern und Registrierung erneut prüfen.
CompanyOperationMissing|Company operation was not found in this environment.|Action introuvable dans cet environnement.|Firmenauftrag wurde in dieser Umgebung nicht gefunden.
ConfirmCompanyRegistration|Register this company with Digiteal for sending and receiving invoices, credit notes, Invoice Responses and MLRs? The company and contact information will be submitted for participant registration and directory publication.|Inscrire cette entreprise chez Digiteal pour envoyer et recevoir factures, notes de crédit, réponses et MLR ? Les données de l’entreprise et du contact seront transmises pour l’inscription et la publication dans l’annuaire.|Diese Firma bei Digiteal zum Senden und Empfangen von Rechnungen, Gutschriften, Rechnungsantworten und MLR registrieren? Firmen- und Kontaktdaten werden zur Teilnehmerregistrierung und Veröffentlichung im Verzeichnis übertragen.
ConfirmCompanyUpdate|Update this participant's business card at Digiteal using the saved company and contact details? Existing registration and document types are retained.|Actualiser la fiche du participant chez Digiteal avec les données enregistrées de l’entreprise et du contact ? L’inscription et les types de documents sont conservés.|Firmenkarte dieses Teilnehmers bei Digiteal mit den gespeicherten Firmen- und Kontaktdaten aktualisieren? Registrierung und Dokumenttypen bleiben erhalten.
CompanySetupPending|Company action is waiting for or being processed by the background service.|Action en attente ou en cours dans le service d’arrière-plan.|Firmenaktion wartet auf den Hintergrunddienst oder wird verarbeitet.
CompanyJobFailed|The background job failed. Review Logs before retrying.|Le traitement a échoué. Consultez les journaux avant de réessayer.|Hintergrundauftrag fehlgeschlagen. Vor einem erneuten Versuch Logs prüfen.
CompanyOutcomeUnknown|The provider may have processed this action. Automatic resubmission is blocked. Check the registration and provider details before deliberately starting another action.|Le fournisseur a peut-être traité l’action. Aucun renvoi automatique. Vérifiez l’inscription et les données avant une nouvelle action volontaire.|Der Anbieter hat diese Aktion möglicherweise verarbeitet. Automatische Wiederholung ist gesperrt. Registrierung und Anbieterdaten vor einer bewusst neu gestarteten Aktion prüfen.
CompanyAlreadyRegistered|Company is already registered. No registration was submitted.|Entreprise déjà inscrite. Aucune inscription envoyée.|Firma ist bereits registriert. Keine erneute Registrierung übertragen.
CompanyRegistrationSucceeded|Digiteal accepted the company registration. Check registration again to verify its details.|Digiteal a accepté l’inscription. Vérifiez à nouveau ses détails.|Digiteal hat die Firmenregistrierung angenommen. Registrierung erneut prüfen, um die Details zu bestätigen.
CompanyUpdateSucceeded|Digiteal accepted the business-card update.|Digiteal a accepté la mise à jour de la fiche.|Digiteal hat die Aktualisierung der Firmenkarte angenommen.
CompanyProviderRejected|Digiteal rejected the company action. Review its response and saved details.|Digiteal a refusé l’action. Vérifiez sa réponse et les données enregistrées.|Digiteal hat die Firmenaktion abgelehnt. Antwort und gespeicherte Daten prüfen.
CompanyState.Queued|Queued|En attente|Vorgemerkt
CompanyState.Checking|Checking registration|Vérification de l’inscription|Registrierung wird geprüft
CompanyState.Submitting|Submitting company details|Transmission des données|Firmendaten werden übertragen
CompanyState.Succeeded|Completed|Terminé|Abgeschlossen
CompanyState.Failed|Failed|Échec|Fehlgeschlagen
CompanyState.OutcomeUnknown|Outcome unknown|Résultat inconnu|Ergebnis unbekannt
CheckWebhooks|Check webhook configuration|Vérifier les webhooks|Webhook-Konfiguration prüfen
NoWebhooks|No webhook subscriptions were returned.|Aucun abonnement webhook retourné.|Keine Webhook-Abonnements zurückgegeben.
WebhookStatusFailed|Digiteal webhook configuration could not be read. Check the API credentials and permissions.|Lecture des webhooks impossible. Vérifiez les identifiants et les droits API.|Digiteal-Webhook-Konfiguration konnte nicht gelesen werden. API-Zugangsdaten und Berechtigungen prüfen.
WebhookBaseUrlInvalid|Enter only the public HTTPS hostname. The app adds /webhooks/test or /webhooks/live.|Saisissez uniquement le nom d’hôte HTTPS public. L’application ajoute /webhooks/test ou /webhooks/live.|Nur den öffentlichen HTTPS-Hostnamen eingeben. Die App ergänzt /webhooks/test bzw. /webhooks/live.
JobKind.RegisterCompany|Company registration|Inscription de l’entreprise|Firmenregistrierung
JobKind.UpdateCompany|Company details update|Actualisation de l’entreprise|Firmendaten aktualisieren
Event.CompanySetupResult|Company configuration result|Résultat de configuration de l’entreprise|Ergebnis der Firmenkonfiguration
Retention.Description|Archive policy notes|Notes sur la politique d’archivage|Hinweise zur Archivrichtlinie
""";
    private static readonly Dictionary<string,string[]> Values=Rows.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select(x=>x.TrimEnd('\r').Split('|')).ToDictionary(x=>x[0],x=>x.Skip(1).ToArray());
    public static string Text(string key)=>Values.TryGetValue(key,out var value)?value[Language=="fr"?1:Language=="de"?2:0]:key;
    public static void Set(string language){Language=language;foreach(var key in Values.Keys)Application.Current.Resources[key]=Text(key);}
    public static string State(DocumentState state)=>Text(state.ToString());
}
