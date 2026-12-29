# Peppol Workspace — daily use

## Sign in

Open Peppol Workspace. Choose Français, Deutsch or English, enter the internal server address supplied by IT, and select **Continue with Windows account**. Your existing Windows account determines your permissions. The yellow **TEST** banner means that sending returns documents to your own company. The Live banner means real customer deliveries.

## Send an invoice or credit note

1. Export a Peppol-compatible UBL XML file from your ERP system.
2. In **Send documents**, choose or drop the XML files. Peppol is the first delivery route. Only the current import batch appears here. Clearing the batch does not delete archived documents.
3. Open a document to review the invoice, amount, recipient, buyer reference and order reference. Validation runs on the server; use Refresh to see the result. If the app suggests XML corrections, compare the proposed changes with the original. You can defer the review. Approval saves a separate copy and triggers validation again. The original remains archived. Correct any other invoice data in your ERP system and export a new file.
4. Optionally attach the matching ERP PDF before approving delivery. The app can also display a readable PDF rendering of the UBL. Only the PDFs you attach are included in delivery.
5. Check the recipient and select **Send via Peppol**. Review and confirm the prompt. A submission is not yet proof of delivery; check the resulting status and history.

During testing, the original XML is retained and the server validates a separate copy addressed to the configured test participant. Test lookups also use this company identifier. An unregistered company test identifier must be resolved with the administrator/Digiteal before the round-trip test can succeed.

## If the customer is not on Peppol

When the provider definitively reports that the recipient is absent, **Email fallback** becomes available for documents that do not require Peppol. Review the recipient email, subject, message and attached UBL/PDF, then confirm. The lookup and your approval are archived. In Test, the email must use the configured company test mailbox.

An unavailable directory or unsupported document type has a separate result. Neither is treated as proof that the customer is absent. Contact your administrator when the result is unclear.

## Receive and find documents

The **Inbox** receives invoices and credit notes while your PC or app is closed, provided the server and webhook service remain available. Open a document to review and export its UBL or PDF. Use your normal procedure to import the file into your ERP system.

Use **Outbox / Postausgang** for the complete outgoing document list; it includes drafts, failures and completed deliveries. Importing never sends automatically. After restarting the app, previously imported documents remain in Outbox.

Use **Business partners / Geschäftspartner** to find a customer or supplier by name or Peppol identifier. Counts cover the full partner history in the selected environment; the status filter selects partners having a matching document without reducing their displayed history totals. Open a partner for document statuses and direction/status/channel/date filters. Test delivery still returns to your company, while grouping uses original customer identifiers. Administrators can save a Peppol-only restriction here; normal users can view it. Existing document-specific restrictions remain active.

Use **Archive** to search document numbers, companies, identifiers, amounts or currencies. Filter by date, direction, status and delivery method. Previous/Next moves through pages of 100 documents; the result total covers all matching records. Each page remembers its own filters while you navigate. Use **Reset filters** to clear them.

The separate **Overview** dashboard shows all pending outgoing documents, incoming documents received in the last 30 days, confirmed Peppol deliveries in the last 30 days, and documents currently requiring attention. Counts cover the whole selected Test/Live environment. Click a card to open its filtered list. **Import** opens Send documents; the dashboard itself does not upload files. Recent activity shows the ten latest document audit events.

Type dates using the selected language's format, or open the calendar and select a day. The calendar offers previous/next month, Today and Clear. Alt+Down opens it from the date input; Escape closes it. A reversed range or invalid date blocks filtering until corrected.

## Delivery evidence and problems

**History & evidence** records uploads, checks, approvals, sending and provider notifications. **Export evidence** creates a ZIP with original files, reports, provider messages, a timeline and SHA-256 manifest. Keep the full package when investigating a disputed delivery.

- **Submitted; awaiting outcome:** Digiteal accepted processing, with the outcome still pending.
- **Delivered:** the provider reported delivery to the recipient access point. This does not mean a person read the invoice.
- **Accepted by mail server:** your mail server accepted the email. This does not prove customer receipt.
- **Outcome unknown:** a connection interruption or service restart left delivery uncertain. Do not import and send another copy to work around this. Ask an administrator to check the provider and evidence first.
- **Received:** an incoming document was stored by your company server.

Administrators can review failed jobs and, after investigating uncertain delivery, explicitly unlock a new sending attempt with a reason. The history of the earlier attempt remains available.

## Kurzfassung — Deutsch

Mit dem Windows-Firmenkonto anmelden. In **Dokumente senden** die aus dem ERP-System exportierte UBL-Datei wählen, Angaben und Validierung prüfen und den Versand bestätigen. Fehler im ERP-System korrigieren. Bei einem nachweislich nicht registrierten Empfänger kann ein E-Mail-Ersatzversand angeboten werden; Adresse und Anhänge vor dem Bestätigen prüfen. Im Test gehen alle Sendungen an die eigene Firma. Bei **Ergebnis unbekannt** zuerst den Administrator einschalten. Eingehende Belege finden Sie im **Posteingang**, Belege und Versandnachweise im **Archiv**.

## Résumé — Français

Connectez-vous avec votre compte Windows professionnel. Dans **Envoyer des documents**, choisissez le fichier UBL exporté de votre ERP, vérifiez les données et la validation, puis confirmez l’envoi. Corrigez les erreurs dans votre ERP. Si l’absence du destinataire est confirmée, un envoi par e-mail peut être proposé : vérifiez l’adresse et les pièces jointes avant de confirmer. En test, tous les envois reviennent à votre entreprise. En cas de **Résultat inconnu**, demandez d’abord une vérification à l’administrateur. Retrouvez les documents entrants dans la **Boîte de réception** et les preuves d’envoi dans les **Archives**.
