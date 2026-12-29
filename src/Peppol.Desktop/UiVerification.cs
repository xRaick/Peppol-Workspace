using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Peppol.Contracts;
namespace Peppol.Desktop;

internal sealed class VerificationHandler(Func<HttpRequestMessage,Task<HttpResponseMessage>> respond):HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)=>respond(request);
    internal static HttpResponseMessage Json<T>(T value)=>new(HttpStatusCode.OK){Content=JsonContent.Create(value,options:ApiClient.Json)};
}
internal static class UiVerification
{
    public static async Task Run(MainWindow window,string folder)
    {
        Theme.Apply(false);
        Directory.CreateDirectory(folder);var checks=new List<string>();
        void Check(string label,bool condition){if(!condition)throw new InvalidOperationException(label);checks.Add("PASS: "+label);}
        await window.VerifyNavigationAndResponses();checks.Add("PASS: dedicated pages, retained filters, card destinations, selection actions and late-response rejection");
        await VerifyDirectory(checks);
        await VerifyDocumentViews(folder,checks);
        await VerifyDownloads(folder,checks);
        await VerifySendConfirmation(folder,checks);
        await VerifyExpanders(folder,checks);
        await VerifyXmlDrop(folder,checks);
        await VerifySimulation(folder,checks);
        await VerifyFallbackReview(folder,checks);
        await VerifyPeppolPdf(folder,checks);
        await VerifyXmlCorrections(folder,checks);
        await VerifyAutomaticXmlCorrections(folder,checks);
        await window.VerifyUploadCorrectionReview();
        checks.Add("PASS: new uploads are checked for corrections after validation even when the upload page is no longer selected.");
        await VerifyInvoiceContactAndOldServer(folder,checks);
        await VerifyReceivedAttachments(folder,checks);
        await VerifyInboxProcessing(folder,checks);
        new SettingsPage(null,PreviewData.Settings()).VerifyCompanyControls();checks.Add("PASS: company and webhook actions require saved settings and an explicit check; queued and uncertain outcomes block repeated mutation");
        new SettingsPage(null,PreviewData.Settings()).VerifyDiagnosticControls();checks.Add("PASS: diagnostic actions disable during work and require saving changed settings before testing");
        foreach(var language in new[]{"de","fr","en"})
        {
            foreach(var screen in new[]{"Login","Overview","StandardView","Send","Outbox","Inbox","Partners","PartnerDetail","Directory","Archive","Settings","SettingsCompany","SettingsWebhooks","SettingsEmail","SettingsDigiteal","SettingsSimulation","Logs","LogEntries"})
                await window.CapturePreview(Path.Combine(folder,$"{language}-{screen}-populated-100.png"),language,screen);
        }
        foreach(var screen in new[]{"Login","Overview","StandardView","Send","Outbox","Inbox","Partners","PartnerDetail","Directory","Archive","Settings","SettingsCompany","SettingsWebhooks","SettingsEmail","SettingsDigiteal","SettingsSimulation","Logs","LogEntries"})
        {
            await window.CapturePreview(Path.Combine(folder,$"de-{screen}-empty-100.png"),"de",screen,false);
            foreach(var scale in new[]{1.25,1.5,2d})await window.CapturePreview(Path.Combine(folder,$"de-{screen}-populated-{scale*100:0}.png"),"de",screen,true,scale);
        }
        window.Width=1100;window.Height=730;
        foreach(var language in new[]{"de","fr","en"})foreach(var screen in new[]{"Send","Settings","Directory"})await window.CapturePreview(Path.Combine(folder,$"{language}-{screen}-minimum-window.png"),language,screen);
        window.Width=1440;window.Height=930;
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var picker=new ModernDatePicker{SelectedDate=new DateTime(2026,10,22)};var calendar=picker.CalendarVisual();calendar.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));calendar.Arrange(new Rect(calendar.DesiredSize));calendar.UpdateLayout();var bitmap=new RenderTargetBitmap((int)calendar.ActualWidth,(int)calendar.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(calendar);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(folder,language+"-calendar.png")))encoder.Save(stream);
            Check(language+" calendar offers individual dates and localized headings",Descendants(calendar).OfType<Button>().Count()==35);
            var date=(Button)Descendants(calendar).OfType<Button>().First(x=>x.Content is string text&&text=="15");date.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Check(language+" calendar selection updates the filter date",picker.SelectedDate==new DateTime(2026,10,15));
            picker.Measure(new Size(200,50));picker.Arrange(new Rect(0,0,200,50));var input=Descendants(picker).OfType<TextBox>().Single();picker.Reset();input.Text="31/02/2026";Check(language+" invalid typed date blocks filtering",picker.HasError);picker.Reset();Check(language+" reset clears invalid text even when the selected date was already empty",input.Text==""&&!picker.HasError&&picker.SelectedDate==null);
        }
        Check("dialog action buttons retain a non-null shared theme",Ui.Button("Save",()=>{}).Style!=null);
        Check("window retains resize chrome and all four system command bindings",System.Windows.Shell.WindowChrome.GetWindowChrome(window)!=null&&window.CommandBindings.Count==4&&window.ResizeMode==ResizeMode.CanResize);
        Check("executable/title bar icon includes nine sizes",new IconBitmapDecoder(Application.GetResourceStream(new Uri("Assets/Peppol.ico",UriKind.Relative)).Stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames.Count==9);
        Check("primary text contrast meets 4.5:1",Contrast(Ui.Color("#19243A"),Brushes.White)>4.5&&Contrast(Ui.Brush("Muted"),Ui.Color("#F5F7FB"))>4.5&&Contrast(Ui.Color("#285CE4"),Brushes.White)>4.5);
        await window.VerifyThemeState();checks.Add("PASS: night mode updates existing brushes without rebuilding pages, changing filters or switching permissions; login and account toggles stay synchronized");
        var darkFolder=Path.Combine(folder,"night");Directory.CreateDirectory(darkFolder);Theme.Apply(true);
        foreach(var language in new[]{"de","fr","en"})foreach(var screen in new[]{"Login","Overview","Send","Outbox","Inbox","Archive","Partners","PartnerDetail","Directory","Settings","SettingsEmail","SettingsCompany","SettingsWebhooks","SettingsSimulation","Logs","LogEntries","StandardView"})await window.CapturePreview(Path.Combine(darkFolder,$"{language}-{screen}.png"),language,screen);
        foreach(var scale in new[]{1.25,1.5,2d})await window.CapturePreview(Path.Combine(darkFolder,$"de-Archive-{scale*100:0}.png"),"de","Archive",true,scale);
        await VerifyDocumentViews(darkFolder,checks);await VerifyDownloads(darkFolder,checks);
        await VerifySendConfirmation(darkFolder,checks);
        await VerifyExpanders(darkFolder,checks);
        await VerifyXmlDrop(darkFolder,checks);
        await VerifySimulation(darkFolder,checks);
        await VerifyFallbackReview(darkFolder,checks);
        await VerifyPeppolPdf(darkFolder,checks);
        await VerifyXmlCorrections(darkFolder,checks);
        await VerifyReceivedAttachments(darkFolder,checks);
        await VerifyInboxProcessing(darkFolder,checks);
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var picker=new ModernDatePicker{SelectedDate=new DateTime(2026,11,10)};var calendar=picker.CalendarVisual();RenderElement(calendar,Path.Combine(darkFolder,language+"-calendar.png"));
            var document=PreviewData.Documents(true)[0];var detail=new Peppol.Contracts.DocumentDetail(document,[new(Guid.NewGuid(),"original.xml","Original","TEST",100)],[],"","");var download=DocumentDownloads.MenuButton(detail,_=>{});RenderElement(download.ContextMenu,Path.Combine(darkFolder,language+"-download-menu.png"));
            var dialog=new EmailWindow(new Peppol.Contracts.EmailDraft("test@company.example","TEST - PDF and XML","Preview only: no message will be sent.",[]));dialog.Show();try{await Capture.Save(dialog,Path.Combine(darkFolder,language+"-email-dialog.png"));}finally{dialog.Close();}
        }
        foreach(var state in Enum.GetValues<Peppol.Contracts.DocumentState>()){var colors=DocumentPresentation.Palette(state);Check("night status contrast "+state,Contrast(new SolidColorBrush(Theme.Resolve(colors.Foreground,true)),new SolidColorBrush(Theme.Resolve(colors.Background,true)))>=4.5);}
        Check("night primary and muted text contrast",Contrast(Ui.Brush("Ink"),Ui.Color("#FFFFFF"))>=4.5&&Contrast(Ui.Brush("Muted"),Ui.Color("#F5F7FB"))>=4.5&&Contrast(Brushes.White,Theme.Brush("PrimaryFill"))>=4.5);
        foreach(var language in new[]{"de","fr","en"})await window.VerifyBlockedLogin(darkFolder,language);
        Theme.Apply(false);foreach(var language in new[]{"de","fr","en"})await window.VerifyBlockedLogin(folder,language);
        checks.Add("PASS: unapproved login is rejected in the real login handler without connecting or changing saved preferences; localized light/night error previews captured");
        Theme.Apply(false);
        checks.Add("PASS: "+Directory.GetFiles(folder,"*.png",SearchOption.AllDirectories).Length+" labelled offline renders generated (three languages; light/night; render scales; dialogs and minimum window)");
        checks.Add("LIMIT: render scaling is not a physical per-monitor DPI or OS input test. Native snapping, title-bar dragging, taskbar behavior, screen reader and full keyboard walkthrough require acceptance on the target PCs.");
        var version=typeof(UiVerification).Assembly.GetName().Version!.ToString(3);
        File.WriteAllText(Path.Combine(folder,"UI-VALIDATION.md"),$"# Peppol Workspace {version} visual verification\n\n"+string.Join("\n\n",checks)+"\n");
    }

    private static async Task VerifyXmlCorrections(string folder,List<string> checks)
    {
        var review=new Peppol.Contracts.XmlCorrectionReview("source","corrected",
        [
            new("LU-RCS-001","XmlRepairRegistration","LU00000101","B00042","<cbc:CompanyID>LU00000101</cbc:CompanyID>","<cbc:CompanyID>B00042</cbc:CompanyID>"),
            new("UBL-CR-678","XmlRepairDocumentTax","UNCL5305","","<cbc:ID schemeID=\"UNCL5305\">S</cbc:ID>","<cbc:ID>S</cbc:ID>"),
            ..Enumerable.Repeat(new Peppol.Contracts.XmlCorrectionChange("UBL-CR-679","XmlRepairItemTax","UNCL5305","","<cbc:ID schemeID=\"UNCL5305\">S</cbc:ID>","<cbc:ID>S</cbc:ID>"),3)
        ]);
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            var dialog=new XmlCorrectionWindow("TEST-XML-CORRECTIONS",review);
            dialog.Show();
            try
            {
                await Capture.Save(dialog,Path.Combine(folder,$"{language}-XmlCorrections.png"));
                var texts=Descendants(dialog).OfType<TextBlock>().Select(block=>block.Text).ToArray();
                if(!texts.Contains(string.Format(L.Text("XmlRepairMany"),5))||!texts.Contains("3")||
                   !review.Changes.All(change=>texts.Contains(L.Text(change.Field))))
                    throw new InvalidOperationException("The plain-language correction review does not show all changes.");
                var expander=Descendants(dialog).OfType<Expander>().Single();
                if(expander.IsExpanded||expander.Content!=null)
                    throw new InvalidOperationException("XML details must start collapsed.");
                expander.IsExpanded=true;
                await Capture.Save(dialog,Path.Combine(folder,$"{language}-XmlCorrections-details.png"));
                if(!Descendants(expander).OfType<TextBox>().Any(box=>box.Text.Contains("B00042",StringComparison.Ordinal)))
                    throw new InvalidOperationException("The correction XML preview could not be opened.");
            }
            finally{dialog.Close();}
        }
        checks.Add("PASS: five XML corrections grouped in DE/FR/EN, with technical details collapsed by default.");
    }

    private static async Task VerifyAutomaticXmlCorrections(string folder,List<string> checks)
    {
        L.Set("de");
        var document=PreviewData.Documents(true).First(doc=>doc.Direction=="Outgoing");
        var validationPending=true;
        var repairsAvailable=true;
        var reviewRequests=0;
        var approvals=0;
        var review=new XmlCorrectionReview("source","corrected",
            [new("UBL-CR-678","XmlRepairDocumentTax","","","","")]);
        using var handler=new VerificationHandler(async request=>
        {
            if(!request.RequestUri!.AbsolutePath.EndsWith("/xml-corrections",StringComparison.Ordinal))
            {
                var shown=document with{State=validationPending?DocumentState.Imported:DocumentState.Ready};
                return VerificationHandler.Json(new DocumentDetail(shown,[],[],"","",CanRepairXml:!validationPending&&approvals==0,ValidationPending:validationPending));
            }
            if(request.Method==HttpMethod.Post)
            {
                var approval=await request.Content!.ReadFromJsonAsync<XmlCorrectionApproval>(ApiClient.Json);
                if(approval!=new XmlCorrectionApproval(true,"source","corrected"))
                    throw new InvalidOperationException("The approved proposal was not submitted with both hashes.");
                approvals++;
                validationPending=true;
                return VerificationHandler.Json(new Peppol.Contracts.ActionResult("XmlRepairValidationQueued"));
            }
            reviewRequests++;
            return VerificationHandler.Json(repairsAvailable?review:review with{Changes=[]});
        });
        using var http=new HttpClient(handler){BaseAddress=new Uri("https://example.test/")};
        using var client=new ApiClient(http);
        var window=new DocumentWindow(client,document.Id,false){ShowInTaskbar=false};
        window.Show();
        window.Activate();
        try
        {
            await Capture.Save(window,Path.Combine(folder,"de-XmlCorrections-Waiting.png"));
            if(reviewRequests!=0||Application.Current.Windows.OfType<XmlCorrectionWindow>().Any())
                throw new InvalidOperationException("The app offered corrections while validation was running.");

            validationPending=false;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
            XmlCorrectionWindow? dialog=null;
            while(dialog==null)
            {
                await Task.Delay(50,timeout.Token);
                dialog=Application.Current.Windows.OfType<XmlCorrectionWindow>().SingleOrDefault(w=>w.IsVisible);
            }
            await Capture.Save(dialog,Path.Combine(folder,"de-XmlCorrections-Automatic.png"));
            var later=Descendants(dialog).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==L.Text("XmlRepairLater"));
            later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if(reviewRequests!=1||approvals!=0||!client.XmlCorrections.WasReviewed(document.Id))
                throw new InvalidOperationException("Deferring the automatic review should record the offer without approving it.");

            await client.XmlCorrections.Review(client,window,document,()=>true);
            if(reviewRequests!=1)throw new InvalidOperationException("The app repeated a deferred offer.");

            var manual=window.Dispatcher.InvokeAsync(()=>client.XmlCorrections.Review(client,window,document)).Task.Unwrap();
            dialog=null;
            while(dialog==null)
            {
                await Task.Delay(50,timeout.Token);
                dialog=Application.Current.Windows.OfType<XmlCorrectionWindow>().SingleOrDefault(w=>w.IsVisible);
            }
            var apply=Descendants(dialog).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==L.Text("XmlRepairApply"));
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var message=await manual.WaitAsync(timeout.Token);
            if(message!=L.Text("XmlRepairValidationQueued")||approvals!=1)
                throw new InvalidOperationException("Opening the manual review after deferring did not allow explicit approval.");

            repairsAvailable=false;
            var clean=document with{Id=Guid.NewGuid()};
            if(await client.XmlCorrections.Review(client,window,clean,()=>true)!=null||
                !client.XmlCorrections.WasReviewed(clean.Id)||approvals!=1)
                throw new InvalidOperationException("A document with no available repairs did not stay quiet.");
        }
        finally
        {
            foreach(var dialog in window.OwnedWindows.OfType<XmlCorrectionWindow>().ToArray())dialog.Close();
            window.Close();
        }
        checks.Add("PASS: an open document offers corrections once after validation, clean documents stay quiet, and approval queues revalidation.");
    }

    private static async Task VerifyInvoiceContactAndOldServer(string folder,List<string> checks)
    {
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            var ready=PreviewData.Documents(true).First(doc=>doc.Direction=="Outgoing") with{State=Peppol.Contracts.DocumentState.Ready};
            var oldDetail=new Peppol.Contracts.DocumentDetail(ready,[],[],"","",CanRepairXml:false);
            using var handler=new VerificationHandler(request=>Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("/xml-corrections",StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.NotFound){RequestMessage=request} : VerificationHandler.Json(oldDetail)));
            using var http=new HttpClient(handler){BaseAddress=new Uri("https://example.test/")};
            using var client=new ApiClient(http);
            var window=new DocumentWindow(client,ready.Id,false);
            window.Show();
            try
            {
                await Capture.Save(window,Path.Combine(folder,$"{language}-OldServerRepairAction.png"));
                if(!Descendants(window).OfType<Button>().Any(button=>System.Windows.Automation.AutomationProperties.GetName(button)==L.Text("ReviewXmlCorrections")))
                    throw new InvalidOperationException("Older server response hid the XML correction action.");
                try{await client.Get<Peppol.Contracts.XmlCorrectionReview>($"documents/{ready.Id}/xml-corrections");throw new InvalidOperationException("Expected old-server compatibility message.");}
                catch(ApiException ex)when(ex.Message==L.Text("XmlRepairServerUpdate")){}
                var address="billing@example.test";
                var negative=oldDetail with{Document=ready with{State=Peppol.Contracts.DocumentState.RecipientMissing},PartnerInvoiceEmail=address};
                if(!DocumentWindow.InvoiceEmailMessage(negative).Contains(address,StringComparison.Ordinal)||DocumentWindow.InvoiceEmailMessage(oldDetail with{PartnerInvoiceEmail=address}).Length>0)
                    throw new InvalidOperationException("Invoice email is missing after a negative recipient result or displayed during a positive result.");
            }
            finally{window.Close();}
            await VerifyStandardUserInvoiceEmail(folder,language,ready);
        }
        checks.Add("PASS: the repair action stays visible on older servers, 404 gives update guidance, and negative recipient results display the maintained invoice contact in German, French, and English.");
        checks.Add("PASS: standard users can edit and save invoice email addresses while delivery policy stays read-only and old servers show update guidance in all three languages.");
    }

    private static async Task VerifyStandardUserInvoiceEmail(string folder,string language,DocumentView document)
    {
        const string address="billing@example.test";
        var oldServer=false;
        var saved=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler=new VerificationHandler(async request=>
        {
            if(oldServer)return new HttpResponseMessage(HttpStatusCode.NotFound){RequestMessage=request};
            var change=await request.Content!.ReadFromJsonAsync<PartnerInvoiceEmailUpdate>(ApiClient.Json);
            if(request.Method!=HttpMethod.Put||request.RequestUri!.AbsolutePath!="/api/partners/invoice-email"||
                request.RequestUri.Query!="?identifier="+Uri.EscapeDataString(document.Recipient)||
                change!=new PartnerInvoiceEmailUpdate(address,document.Environment))
                throw new InvalidOperationException("The invoice email form sent an unexpected request.");
            return VerificationHandler.Json(new Peppol.Contracts.ActionResult("Saved"));
        });
        using var http=new HttpClient(handler){BaseAddress=new Uri("https://example.test/")};
        using var client=new ApiClient(http);
        var partners=new PartnersPage();
        partners.Select(document.Recipient);
        partners.ShowDetail(new(document.Recipient,document.Party,1,0,1,0,DateTimeOffset.UtcNow,true),new([document],1,0,100,false),false,client,document.Environment);
        partners.Changed=()=>saved.TrySetResult();
        var window=new Window{Content=partners,Title=L.Text("ArchivedPartners"),Width=1150,Height=550};
        window.Show();
        try
        {
            var descendants=Descendants(partners).ToArray();
            var field=descendants.OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)==L.Text("PartnerInvoiceEmail"));
            var save=descendants.OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)==L.Text("SavePartnerInvoiceEmail"));
            var policy=descendants.OfType<CheckBox>().Single(x=>Equals(x.Content,L.Text("PeppolOnly")));
            if(field.IsReadOnly||!save.IsEnabled||!save.IsVisible||policy.IsEnabled||policy.IsChecked!=true)
                throw new InvalidOperationException("Standard-user invoice email controls are incorrect.");
            field.Text=address;
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await saved.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Capture.Save(window,Path.Combine(folder,$"{language}-PartnerInvoiceEmail-standard.png"));
            oldServer=true;
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await System.Windows.Threading.Dispatcher.Yield();
            if(!Descendants(partners).OfType<TextBlock>().Any(x=>x.Text==L.Text("PartnerInvoiceEmailServerUpdate")))
                throw new InvalidOperationException("Expected server update guidance when saving invoice email.");
        }
        finally{window.Close();}
    }
    private static async Task VerifyInboxProcessing(string folder,List<string> checks)
    {
        var invoice=PreviewData.Documents(true).Single(document=>document.Direction=="Incoming");
        var preview=Peppol.Core.InvoiceReader.Read(File.ReadAllBytes("samples/TEST-Invoice.xml"));
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            var detail=new Peppol.Contracts.DocumentDetail(invoice,[],[],"","",Invoice:preview);
            var actions=new List<bool>();
            using var handler=new VerificationHandler(async request=>
            {
                if(request.Method!=HttpMethod.Put)return VerificationHandler.Json(detail);
                if(request.RequestUri!.AbsolutePath!=$"/api/documents/{invoice.Id}/inbox-processing")
                    throw new InvalidOperationException("Unexpected invoice processing route.");
                var update=await request.Content!.ReadFromJsonAsync<Peppol.Contracts.InboxProcessingUpdate>();
                var processed=update?.Processed??throw new InvalidOperationException("Processing selection was not submitted.");
                actions.Add(processed);
                detail=detail with{Document=invoice with{InboxProcessed=processed}};
                return VerificationHandler.Json(new Peppol.Contracts.ActionResult(processed?"InboxProcessed":"InboxUnprocessed"));
            });
            using var http=new HttpClient(handler){BaseAddress=new Uri("https://preview.invalid/")};
            using var api=new ApiClient(http);
            var window=new DocumentWindow(api,invoice.Id,false);
            Button FindAction(string key)=>Descendants(window).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==L.Text(key));
            window.Show();
            try
            {
                await Capture.Save(window,Path.Combine(folder,language+"-invoice-unprocessed.png"));
                FindAction("MarkInboxProcessed").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Capture.Save(window,Path.Combine(folder,language+"-invoice-processed.png"));
                FindAction("ReopenInboxInvoice").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Capture.Save(window,Path.Combine(folder,language+"-invoice-reopened.png"));
                if(!actions.SequenceEqual(new[]{true,false})||!FindAction("MarkInboxProcessed").IsEnabled)
                    throw new InvalidOperationException("Marking and reopening must update the displayed invoice.");
            }
            finally{window.Close();}
            var inbox=new DocumentsPage("Inbox");
            foreach(var status in new[]{"InboxUnprocessed","InboxProcessed"})
            {
                inbox.StatusFilter.SelectedItem=inbox.StatusFilter.Items.OfType<FilterItem>().Single(item=>item.Key==status);
                if(!inbox.Query().Contains("&status="+status+"&",StringComparison.Ordinal))
                    throw new InvalidOperationException("Inbox filter must submit the selected processing status.");
            }
        }
        checks.Add("PASS: standard users can mark and reopen an invoice, with localized inbox filters and detail views in light/night mode");
    }

    private static async Task VerifyReceivedAttachments(string folder,List<string> checks)
    {
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var id=Guid.NewGuid();var sourceId=Guid.NewGuid();var item=new Peppol.Contracts.EmbeddedDocumentView(0,"ERP-Rechnung.pdf","ERP-Rechnung.pdf","application/pdf","Invoice PDF supplied by the sender","ERP-2026-0142",77948,new string('A',64));var broken=new Peppol.Contracts.EmbeddedDocumentView(1,"Supporting-document.pdf","Supporting-document.pdf","application/pdf","","SUP-1",0,"","EmbeddedInvalidBase64");var mode="populated";
            using var handler=new VerificationHandler(_=>Task.FromResult(mode=="error"?new HttpResponseMessage(HttpStatusCode.ServiceUnavailable):VerificationHandler.Json(new Peppol.Contracts.EmbeddedDocumentsView(sourceId,new string('B',64),mode=="empty"?[]:[item,broken]))));using var http=new HttpClient(handler){BaseAddress=new Uri("https://preview.invalid/")};using var api=new ApiClient(http);var panel=new ReceivedAttachmentsView(api,id);var dialog=new DialogWindow{Title=L.Text("EmbeddedDocuments"),Width=1100,Height=740,Content=panel};dialog.Show();
            try
            {
                await Capture.Save(dialog,Path.Combine(folder,language+"-received-attachments.png"));if(panel.DownloadButton.IsEnabled)throw new InvalidOperationException("Download must require selected attachment.");panel.Files.SelectedIndex=0;if(!panel.DownloadButton.IsEnabled||panel.SelectedRoute()?.Contains("sourceId="+sourceId.ToString("D"))!=true||panel.SelectedRoute()?.Contains(new string('B',64))!=true)throw new InvalidOperationException("Attachment download must bind to reviewed source.");await Capture.Save(dialog,Path.Combine(folder,language+"-received-attachment-selected.png"));panel.Files.SelectedIndex=1;if(panel.DownloadButton.IsEnabled||panel.SelectedRoute()!=null)throw new InvalidOperationException("Invalid attachment must not be downloadable.");await Capture.Save(dialog,Path.Combine(folder,language+"-received-attachment-invalid.png"));mode="empty";await panel.Reload();if(panel.Files.Items.Count!=0||panel.DownloadButton.IsEnabled)throw new InvalidOperationException("Empty attachments state must disable download.");await Capture.Save(dialog,Path.Combine(folder,language+"-received-attachments-empty.png"));mode="error";await panel.Reload();if(panel.Files.Items.Count!=0||panel.SelectedRoute()!=null)throw new InvalidOperationException("Failed reload must clear stale download selection.");await Capture.Save(dialog,Path.Combine(folder,language+"-received-attachments-error.png"));mode="populated";await panel.Reload();if(panel.Files.Items.Count!=2)throw new InvalidOperationException("Attachment load must recover after error.");
            }finally{dialog.Close();}
            var document=PreviewData.Documents(true)[0] with{Id=id,Direction="Incoming",State=Peppol.Contracts.DocumentState.Received};var detail=new Peppol.Contracts.DocumentDetail(document,[],[],"","");var callback=false;var menu=DocumentDownloads.MenuButton(detail,_=>{},()=>callback=true);var command=menu.ContextMenu.Items.OfType<MenuItem>().Single(i=>Equals(i.Header,L.Text("EmbeddedDocuments")));command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(!callback)throw new InvalidOperationException("Download menu must navigate to embedded attachments.");
            using var documentHandler=new VerificationHandler(request=>Task.FromResult(request.RequestUri!.AbsolutePath.EndsWith("/embedded",StringComparison.Ordinal)?VerificationHandler.Json(new Peppol.Contracts.EmbeddedDocumentsView(sourceId,new string('B',64),[item])):VerificationHandler.Json(detail)));using var documentHttp=new HttpClient(documentHandler){BaseAddress=new Uri("https://preview.invalid/")};using var documentApi=new ApiClient(documentHttp);var documentWindow=new DocumentWindow(documentApi,id,false);documentWindow.Show();try
            {
                await Capture.Save(documentWindow,Path.Combine(folder,language+"-received-document.png"));var documentTabs=Descendants(documentWindow).OfType<TabControl>().Single();var embeddedTab=documentTabs.Items.OfType<TabItem>().Single(t=>Equals(t.Header,L.Text("EmbeddedDocuments")));documentTabs.SelectedItem=embeddedTab;await Capture.Save(documentWindow,Path.Combine(folder,language+"-received-document-attachments.png"));if(!Descendants(documentWindow).OfType<ReceivedAttachmentsView>().Any(v=>v.Files.Items.Count==1))throw new InvalidOperationException("Incoming document tab must load attachments for a normal user.");
            }finally{documentWindow.Close();}
        }
        checks.Add("PASS: received attachment list/selection, exact source-bound download route, invalid/empty/error/recovery states, and normal-user download-menu action; DE/FR/EN light/night previews");
    }
    private static async Task VerifyPeppolPdf(string folder,List<string> checks)
    {
        var original=File.ReadAllBytes("samples/TEST-Invoice.xml");var pdf="%PDF-1.4\nERP PREVIEW\n%%EOF"u8.ToArray();var copy=Peppol.Core.PeppolAttachments.EmbedPdf(Peppol.Core.Ubl.TestCopy(original,"Example Supplier","1 Example Street","Example City","L-1234","9938:LU00000101","LU","LU00000101"),pdf,"Navision-Rechnung.pdf",Guid.NewGuid());
        copy=Peppol.Core.PeppolAttachments.EmbedPdf(copy,pdf,"Lieferschein.pdf",Guid.NewGuid());
        var artifact=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"transmission.xml","Transmission","preview-sha256",copy.Length);var invoice=Peppol.Core.InvoiceReader.Read(original);var view=PreviewData.Documents(true)[0] with{State=Peppol.Contracts.DocumentState.Ready,Environment=Peppol.Contracts.DeliveryEnvironment.Test};
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var first=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"Navision-Rechnung.pdf","NavisionPdf","first",78000);var second=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"Lieferschein.pdf","NavisionPdf","second",34000);var detail=new Peppol.Contracts.DocumentDetail(view,[artifact,first,second],[],"","",Invoice:invoice,CanAttachPdf:true);var state=view.State;var posted=false;
            using var handler=new VerificationHandler(request=>
            {
                if(request.Method==HttpMethod.Post){posted=request.RequestUri!.Query.Contains("peppol=true&append=true")&&request.Content is MultipartFormDataContent form&&form.Count()==2;state=Peppol.Contracts.DocumentState.Imported;return Task.FromResult(VerificationHandler.Json(new Peppol.Contracts.ActionResult("PeppolPdfValidationQueued")));}
                return Task.FromResult(VerificationHandler.Json(detail with{Document=view with{State=state}}));
            });using var http=new HttpClient(handler){BaseAddress=new Uri("https://preview.invalid/")};using var api=new ApiClient(http);
            var dialog=new DocumentWindow(api,view.Id,false);dialog.Show();try
            {
                await Capture.Save(dialog,Path.Combine(folder,language+"-PeppolPdf-ready.png"));
                if(!Descendants(dialog).OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==L.Text("AddPdfFiles")))throw new InvalidOperationException("Peppol PDF action missing.");
                var tabs=Descendants(dialog).OfType<TabControl>().Single();
                tabs.SelectedItem=tabs.Items.OfType<TabItem>().Single(tab=>Equals(tab.Header,L.Text("OutgoingPdfs")+" (2)"));
                await Capture.Save(dialog,Path.Combine(folder,language+"-outgoing-pdf-attachments.png"));
                var grid=Descendants(dialog).OfType<DataGrid>().Single();
                if(grid.Items.Count!=2)throw new InvalidOperationException("Both attached PDFs must be visible before sending.");
            }finally{dialog.Close();}
            var file=Path.GetFullPath("work/peppol-pdf-ui.pdf");File.WriteAllBytes(file,pdf);var otherFile=Path.GetFullPath("work/peppol-pdf-other.pdf");File.WriteAllBytes(otherFile,pdf);await api.AttachPdfs(view.Id,[file,otherFile],peppol:true);if(!posted)throw new InvalidOperationException("Peppol PDF upload must request transmission validation.");
            var pending=new DocumentWindow(api,view.Id,false);pending.Show();try{await Capture.Save(pending,Path.Combine(folder,language+"-PeppolPdf-validating.png"));if(Descendants(pending).OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==L.Text("Send")))throw new InvalidOperationException("Pending PDF validation must not offer sending.");}finally{pending.Close();}
            var recipient=SendConfirmationWindow.ReadRecipient(detail,copy);var review=new SendConfirmationWindow(detail,recipient,Peppol.Core.PeppolAttachments.Read(copy));review.Show();try{await Capture.Save(review,Path.Combine(folder,language+"-PeppolPdf-send-review.png"));Descendants(review).OfType<ScrollViewer>().First().ScrollToBottom();await Capture.Save(review,Path.Combine(folder,language+"-PeppolPdf-send-attachments.png"));if(!new[]{"Navision-Rechnung.pdf","Lieferschein.pdf"}.All(name=>Descendants(review).OfType<TextBlock>().Any(t=>t.Text.Contains(name))))throw new InvalidOperationException("Reviewed embedded PDF must be listed.");}finally{review.Close();}
        }
        checks.Add("PASS: ERP PDF action, validated-transmission upload route, no Send while validation pending, and exact embedded attachment review; DE/FR/EN light/night previews");
    }
    private static async Task VerifyFallbackReview(string folder,List<string> checks)
    {
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var doc=new Peppol.Core.StoredDocument{Number="TEST-FALLBACK-20261110-002",Amount=117,Currency="EUR",Environment=Peppol.Contracts.DeliveryEnvironment.Test};var text=(Subject:"[TEST SIMULATION] "+L.Text("Invoice")+" "+doc.Number,Body:language=="de"?"Guten Tag,\n\nanbei erhalten Sie unsere Testrechnung über 117,00 EUR.\n\nMit freundlichen Grüßen\nDEMO Luxembourg S.A.":language=="fr"?"Bonjour,\n\nVeuillez trouver notre facture de test de 117,00 EUR.\n\nCordialement,\nDEMO Luxembourg S.A.":"Hello,\n\nPlease find our test invoice for 117.00 EUR attached.\n\nKind regards,\nDEMO Luxembourg S.A.");
            var xml=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),doc.Number+".xml","Transmission",new string('A',64),4154);var pdf=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"Navision-Rechnung-20261110.pdf","NavisionPdf",new string('B',64),77948);
            var draft=new Peppol.Contracts.EmailDraft("billing@example.invalid",text.Subject,text.Body,[xml,pdf],true,new(doc.Number,"Invoice",117,"EUR","Example customer","9938:LU00000000","customer@example.invalid",doc.Environment),"fingerprint");
            var dialog=new EmailWindow(draft,_=>Task.FromResult(draft),()=>Task.FromResult(draft));dialog.Show();
            try
            {
                if(!dialog.ToField.IsReadOnly||!dialog.AttachButton.IsEnabled)throw new InvalidOperationException("Test recipient lock or ERP PDF action missing.");
                await Capture.Save(dialog,Path.Combine(folder,language+"-fallback-review.png"));
                var scroll=Descendants(dialog).OfType<ScrollViewer>().First();scroll.ScrollToBottom();await Capture.Save(dialog,Path.Combine(folder,language+"-fallback-attachments.png"));
                var path=Path.GetFullPath("work/review-erp.pdf");File.WriteAllText(path,"%PDF-1.4\nfixture");dialog.SubjectField.Text="Edited subject";dialog.BodyField.Text="Edited message";await dialog.UploadPdfs([path]);
                if(!dialog.ConfirmButton.IsEnabled||dialog.SubjectField.Text!="Edited subject"||dialog.BodyField.Text!="Edited message")throw new InvalidOperationException("PDF refresh lost email edits.");
            }
            finally{dialog.Close();}
            var approval=new EmailWindow(draft);approval.Loaded+=(_,_)=>approval.Dispatcher.BeginInvoke(new Action(()=>approval.ConfirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
            if(approval.ShowDialog()!=true||approval.Approval?.AttachmentFingerprint!="fingerprint"||approval.Approval.AttachmentIds?.Count!=2)throw new InvalidOperationException("Email review must capture exact approved attachments.");
            var failed=new EmailWindow(draft,_=>throw new InvalidOperationException("Upload failed"));failed.Show();try{await failed.UploadPdfs([Path.GetFullPath("work/review-erp.pdf")]);if(failed.ConfirmButton.IsEnabled)throw new InvalidOperationException("Failed attachment refresh must block stale approval.");}finally{failed.Close();}
            var xmlOnly=draft with{Attachments=[xml]};var confirmations=0;var noPdf=new EmailWindow(xmlOnly){ConfirmWithoutPdf=()=>{confirmations++;return confirmations>1;}};
            noPdf.Loaded+=async(_,_)=>
            {
                await Capture.Save(noPdf,Path.Combine(folder,language+"-fallback-no-pdf.png"));
                noPdf.ConfirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(noPdf.Approval!=null||!noPdf.IsVisible)throw new InvalidOperationException("Cancelling missing-PDF confirmation must leave review open.");
                noPdf.ConfirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            if(noPdf.ShowDialog()!=true||confirmations!=2||noPdf.Approval?.ConfirmedWithoutPdf!=true||noPdf.Approval.AttachmentIds?.Count!=1)throw new InvalidOperationException("XML-only approval needs a separate explicit confirmation.");
            var prompt=new Prompt(L.Text("EmailWithoutPdfConfirm"),true);prompt.Show();try{await Capture.Save(prompt,Path.Combine(folder,language+"-fallback-no-pdf-confirm.png"));}finally{prompt.Close();}
        }
        checks.Add("PASS: localized parsed fallback review and ERP PDF attachment cards; Test recipient locked, edited message preserved, exact manifest approved, failed refresh blocks sending; DE/FR/EN previews");
        checks.Add("PASS: missing PDF warning and localized extra confirmation; cancellation leaves review open, explicit approval records XML-only consent; DE/FR/EN light/night previews");
    }
    private static async Task VerifySendConfirmation(string folder,List<string> checks)
    {
        var original=File.ReadAllBytes("samples/TEST-Invoice.xml");
        var copy=Peppol.Core.Ubl.TestCopy(original,"Example Supplier","1 Example Street","Example City","L-1234","9938:LU00000101","LU","LU00000101");
        var document=PreviewData.Documents(true)[0];
        var originalArtifact=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"original.xml","Original","TEST",original.Length);
        var testArtifact=new Peppol.Contracts.ArtifactView(Guid.NewGuid(),"transmission.xml","Transmission","TEST",copy.Length);
        var invoice=Peppol.Core.InvoiceReader.Read(original);
        var detail=new Peppol.Contracts.DocumentDetail(document,[originalArtifact,testArtifact],[],"","",Invoice:invoice);
        var recipient=SendConfirmationWindow.ReadRecipient(detail,copy);
        if(SendConfirmationWindow.Source(detail)!=testArtifact||recipient.Name!="Example Supplier"||!recipient.Address.Contains("Example City")||recipient.Identifier!="9938:LU00000101")throw new InvalidOperationException("Actual test recipient must come from the transmission XML.");
        var blocked=false;try{SendConfirmationWindow.Source(detail with{Artifacts=[originalArtifact]});}catch(InvalidDataException){blocked=true;}if(!blocked)throw new InvalidOperationException("Missing test transmission must block confirmation.");
        var live=detail with{Document=document with{Environment=Peppol.Contracts.DeliveryEnvironment.Live,Recipient=invoice.Customer.Identifier},Artifacts=[originalArtifact]};
        if(SendConfirmationWindow.Source(live)!=originalArtifact||SendConfirmationWindow.ReadRecipient(live,original)!=invoice.Customer)throw new InvalidOperationException("Live confirmation must use original recipient.");
        blocked=false;try{SendConfirmationWindow.ReadRecipient(live with{Document=live.Document with{Recipient="9938:LU99999999"}},original);}catch(InvalidDataException){blocked=true;}if(!blocked)throw new InvalidOperationException("Recipient mismatch must block confirmation.");
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            foreach(var state in new[]{Peppol.Contracts.DocumentState.Ready,Peppol.Contracts.DocumentState.RecipientMissing,Peppol.Contracts.DocumentState.UnsupportedRecipient})if(DocumentWindow.LookupMessage(detail with{Document=document with{State=state}}).StartsWith("Lookup"))throw new InvalidOperationException("Missing lookup localization.");
            foreach(var target in new[]{(Name:"Test",Detail:detail,Recipient:recipient),(Name:"Live",Detail:live,Recipient:invoice.Customer)})
            {
                var dialog=new SendConfirmationWindow(target.Detail,target.Recipient);dialog.Show();
                try{await Capture.Save(dialog,Path.Combine(folder,$"{language}-SendConfirmation-{target.Name}.png"));}
                finally{dialog.Close();}
            }
        }
        checks.Add("PASS: confirmation uses actual transmitted test recipient, original live recipient, blocks missing/mismatched recipients, localizes lookup outcomes and renders Test/Live review in three languages");
    }
    private static void RenderElement(FrameworkElement element,string path)
    {
        element.ApplyTemplate();element.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));element.Arrange(new Rect(element.DesiredSize));element.UpdateLayout();var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(element.ActualWidth)),Math.Max(1,(int)Math.Ceiling(element.ActualHeight)),96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    private static async Task VerifySimulation(string folder,List<string> checks)
    {
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var invoice=Peppol.Core.InvoiceReader.Read(File.ReadAllBytes("samples/TEST-Invoice.xml"));var doc=PreviewData.Documents(true)[0];
            foreach(var state in new[]{Peppol.Contracts.DocumentState.Ready,Peppol.Contracts.DocumentState.RecipientMissing})
            {
                var simulated=state==Peppol.Contracts.DocumentState.RecipientMissing;
                var detail=new Peppol.Contracts.DocumentDetail(doc with{State=state,LookupSimulated=simulated},[],[],"","",Invoice:invoice,RecipientSimulation:true);
                using var http=new HttpClient(new VerificationHandler(_=>Task.FromResult(VerificationHandler.Json(detail)))){BaseAddress=new Uri("https://preview.invalid/api/")};using var api=new ApiClient(http);var dialog=new DocumentWindow(api,doc.Id,false);dialog.Show();
                try
                {
                    await Capture.Save(dialog,Path.Combine(folder,$"{language}-Simulation-{state}.png"));var buttons=Descendants(dialog).OfType<Button>().ToArray();
                    if(buttons.Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==L.Text("Send")))throw new InvalidOperationException("Simulation must not offer Peppol send.");
                    if(!buttons.Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==L.Text("CheckRecipient")))throw new InvalidOperationException("Simulation must offer recipient check.");
                    if(simulated&&!buttons.Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)==L.Text("Email")))throw new InvalidOperationException("Simulated missing recipient must offer email review.");
                    if(simulated&&!DocumentWindow.LookupMessage(detail).StartsWith(L.Text("SimulationLookupLabel")))throw new InvalidOperationException("Simulated lookup result must be explicit.");
                }
                finally{dialog.Close();}
            }
            var email=new EmailWindow(new Peppol.Contracts.EmailDraft("billing@example.invalid","[TEST SIMULATION] TEST-INVOICE","Synthetic preview; no email sent.",[],true));email.Show();try{await Capture.Save(email,Path.Combine(folder,language+"-Simulation-email-review.png"));}finally{email.Close();}
        }
        checks.Add("PASS: simulation hides Peppol send, offers recipient check and reviewed email after simulated absence, clearly labels results and email approval; standard-user DE/FR/EN light/night previews verified");
    }
    private static async Task VerifyXmlDrop(string folder,List<string> checks)
    {
        var fixtures=Path.GetFullPath("work/drop-input-1.3.15");Directory.CreateDirectory(fixtures);
        var first=Path.Combine(fixtures,"invoice.xml");var second=Path.Combine(fixtures,"credit.XML");var pdf=Path.Combine(fixtures,"document.pdf");
        File.WriteAllText(first,"<Invoice/>");File.WriteAllText(second,"<CreditNote/>");File.WriteAllText(pdf,"not an invoice");
        DataObject Files(params string[] paths){var data=new DataObject();data.SetData(DataFormats.FileDrop,paths);return data;}
        var page=new SendPage{ConfirmDrop=_=>true};var calls=0;string[] imported=[];page.ImportRequested=files=>{calls++;imported=files;};
        if(!page.AllowDrop||!page.DropFiles(Files(first,second,first))||calls!=1||!imported.SequenceEqual(new[]{first,second}))throw new InvalidOperationException("XML file drops must use one normal batch import callback.");
        foreach(var invalid in new[]{Files(first,pdf),Files(fixtures),Files(Path.Combine(fixtures,"missing.xml")),Files(Enumerable.Repeat(first,26).ToArray()),new DataObject(DataFormats.Text,"text")})if(page.DropFiles(invalid))throw new InvalidOperationException("Unsupported drop must be rejected.");
        page.Choose.IsEnabled=false;if(page.DropFiles(Files(first))||calls!=1)throw new InvalidOperationException("Busy import must reject a second drop.");page.Choose.IsEnabled=true;
        page.ConfirmDrop=files=>{if(!files.SequenceEqual(new[]{first,second})||calls!=1||page.DropFiles(Files(first)))throw new InvalidOperationException("No upload or nested drop may happen before confirmation.");return false;};
        if(page.DropFiles(Files(first,second))||calls!=1)throw new InvalidOperationException("Cancelling must not upload.");
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var preview=new SendPage{ImportRequested=_=>{}};preview.HighlightDrop(true);
            var dialog=new DialogWindow{Title=L.Text("Send"),Width=1150,Height=730,Content=preview};dialog.Show();
            try{await Capture.Save(dialog,Path.Combine(folder,language+"-Send-DragDrop.png"));}finally{dialog.Close();}
            var confirmation=new UploadConfirmationWindow(new[]{first,second});
            confirmation.Loaded+=async(_,_)=>{await Capture.Save(confirmation,Path.Combine(folder,language+"-Upload-confirmation.png"));confirmation.CancelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            try{if(confirmation.ShowDialog()!=false)throw new InvalidOperationException("Cancel must reject upload.");}finally{confirmation.Close();}
            var approval=new UploadConfirmationWindow(new[]{first});_ = approval.Dispatcher.BeginInvoke(new Action(()=>approval.ConfirmButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));if(approval.ShowDialog()!=true)throw new InvalidOperationException("Confirm must approve upload.");approval.Close();
        }
        checks.Add("PASS: page-wide XML drops require confirmation before import; Cancel uploads nothing; Confirm imports the reviewed batch once; invalid and busy drops rejected; confirmation and highlight previews in three languages");
    }
    private static async Task VerifyExpanders(string folder,List<string> checks)
    {
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            var expander=new Expander{Header=L.Text("TechnicalDetails"),Content=Ui.Text("{\n  \"status\": \"Accepted by mail server\",\n  \"document\": \"TEST-INVOICE\"\n}",true)};
            var panel=new StackPanel{Margin=new Thickness(24)};panel.Children.Add(new TextBlock{Text=L.Text("History"),Foreground=Ui.Brush("Ink"),FontSize=22,Margin=new Thickness(0,0,0,16)});panel.Children.Add(new Border{Child=expander,Background=Ui.Color("#FFFFFF"),Padding=new Thickness(18),CornerRadius=new CornerRadius(10)});
            var dialog=new DialogWindow{Title=L.Text("TechnicalDetails"),Width=780,Height=380,Content=panel};dialog.Show();
            try
            {
                await Capture.Save(dialog,Path.Combine(folder,language+"-TechnicalDetails-collapsed.png"));
                var toggle=Descendants(expander).OfType<System.Windows.Controls.Primitives.ToggleButton>().Single();
                if(Contrast(expander.Foreground,Ui.Color("#FFFFFF"))<4.5||Contrast(toggle.Foreground,Ui.Color("#FFFFFF"))<4.5)throw new InvalidOperationException("Technical details header contrast failed.");
                toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,true);
                if(!expander.IsExpanded)throw new InvalidOperationException("Expander toggle no longer opens content.");
                await Capture.Save(dialog,Path.Combine(folder,language+"-TechnicalDetails-expanded.png"));
                toggle.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,false);
                if(expander.IsExpanded)throw new InvalidOperationException("Expander toggle no longer closes content.");
            }
            finally{dialog.Close();}
        }
        checks.Add("PASS: technical detail labels and arrows use the themed foreground with at least 4.5:1 contrast; expansion/collapse binding and multilingual light/night previews verified");
    }
    private static async Task VerifyDownloads(string folder,List<string> checks)
    {
        var document=PreviewData.Documents(true)[0];
        Peppol.Contracts.ArtifactView File(string kind,string name)=>new(Guid.NewGuid(),name,kind,"TEST",100);
        var original=File("Original","original.xml");var transmission=File("Transmission","transmission.xml");var rendered=File("Rendering","invoice-rendering.pdf");var attached=File("NavisionPdf","invoice.pdf");
        var detail=new Peppol.Contracts.DocumentDetail(document,[original,transmission,rendered,attached,File("ProviderNotification","callback.json")],[],"","",false);
        if(DocumentDownloads.Original(detail)!=original||DocumentDownloads.Transmitted(detail)!=transmission||DocumentDownloads.Pdfs(detail).Count!=2||DocumentDownloads.Pdfs(detail)[0]!=attached)throw new InvalidOperationException("Download artifact selection failed.");
        var incoming=detail with{Document=document with{Direction="Incoming"}};
        if(DocumentDownloads.Transmitted(incoming)!=null||DocumentDownloads.Original(incoming)!=original)throw new InvalidOperationException("Incoming download selection failed.");
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var panel=new StackPanel{Margin=new Thickness(24)};
            foreach(var row in new[]{detail,incoming,detail with{Artifacts=[]}})
            {
                panel.Children.Add(new TextBlock{Text=L.Text(row.Document.Direction=="Incoming"?"Inbox":"Outbox"),Margin=new Thickness(0,15,0,10),FontSize=20});
                var called=false;Peppol.Contracts.ArtifactView? chosen=null;var button=DocumentDownloads.MenuButton(row,file=>{called=true;chosen=file;});var options=button.ContextMenu.Items.OfType<MenuItem>().ToArray();
                if(row.Artifacts.Count==0&&options.Any(x=>x.IsEnabled))throw new InvalidOperationException("Missing download must be disabled.");
                if(row.Artifacts.Count>0){options[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(!called||chosen!=original)throw new InvalidOperationException("Wrong XML menu selection.");called=false;options.Last().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(!called||chosen!=null)throw new InvalidOperationException("PDF must use the formatted rendering endpoint.");}
                var more=new ContextMenu();more.Items.Add(new MenuItem{Header=L.Text("ExportEvidence")});panel.Children.Add(DocumentHeader.Create(row,button,more,()=>{}));
            }
            var window=new DialogWindow{Title="PREVIEW · XML / PDF",Width=1050,Height=520,Content=panel};window.Show();try{await Capture.Save(window,Path.Combine(folder,language+"-Document-Downloads.png"));}finally{window.Close();}
        }
        var unsafeName=detail with{Document=document with{Number="../A:B\\C"}};
        if(DocumentDownloads.FileName(unsafeName,original).IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidOperationException("Unsafe download filename.");
        checks.Add("PASS: compact header, original/transmitted XML and attached PDF menus; formatted PDF requests; missing downloads disabled; safe filenames; German/French/English previews");
    }
    private static async Task VerifyDocumentViews(string folder,List<string> checks)
    {
        var doc=PreviewData.Documents(true)[0];
        var invoice=new Peppol.Contracts.InvoicePreview(doc.Number,"Invoice","2026-11-09","2026-12-09","EUR",new("Example Supplier","9938:LU00000101","LU00000101","1 Example Street\nL-1234 Example City\nLU",""),new("Beispielkunde SARL","9938:LU00000000","LU00000000","TEST ADDRESS\n1234 Luxembourg\nLU",""),[new("BuyerReference","REF-42"),new("OrderReference","PO-101")],[new("1","Technical service · TEST ONLY","2","HUR","125.00","250.00","17"),new("2","Test material","3","C62","40.00","120.00","17")],[new("TaxExclusiveAmount","370.00"),new("TaxAmount","62.90 EUR"),new("TaxInclusiveAmount","432.90"),new("PayableAmount","432.90")],[new("PaymentID","TEST-2026-0142")],["TEST ONLY — synthetic preview data"]);
        const string report="""[{"Valid":true,"RuleVersion":"Peppol BIS Billing 3.0.21 / 2026.5; PHIVE 4.6.3","Issues":[]},{"Valid":true,"RuleVersion":"Peppol BIS Billing 3.0.21 / 2026.5; PHIVE 4.6.3","Issues":[]}]""";
        var history=new Peppol.Contracts.HistoryView[]{new(DateTimeOffset.UtcNow.AddMinutes(-5),"DEMO\\preview","Imported","TEST-Invoice.xml"),new(DateTimeOffset.UtcNow.AddMinutes(-4),"validation","Validation completed",report),new(DateTimeOffset.UtcNow,"Digiteal","Document received","{\"changeType\":\"PEPPOL_DOCUMENT_RECEIVED\",\"digitealType\":\"INVOICE\"}")};
        var detail=new Peppol.Contracts.DocumentDetail(doc,[],history,"Legacy preview",report,Invoice:invoice);
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);var delivered=detail with{Document=doc with{State=Peppol.Contracts.DocumentState.Delivered},Artifacts=[new(Guid.NewGuid(),"original.xml","Original","TEST",100),new(Guid.NewGuid(),"transmission.xml","Transmission","TEST",100),new(Guid.NewGuid(),"rendering.pdf","RenderingV2","TEST",100)]};
            using var http=new HttpClient(new VerificationHandler(_=>Task.FromResult(VerificationHandler.Json(delivered)))){BaseAddress=new Uri("https://preview.invalid/api/")};using var api=new ApiClient(http);var window=new DocumentWindow(api,doc.Id,true);window.Show();
            try
            {
                await Capture.Save(window,Path.Combine(folder,language+"-Document-CompactHeader.png"));
                if(window.Title!=doc.Number||Descendants(window).OfType<Button>().Count(x=>x.ContextMenu!=null)!=2)throw new InvalidOperationException("Compact header menus failed to load.");
                foreach(var scale in language=="de"?new[]{1.25,1.5,2d}:Array.Empty<double>())await Capture.Save(window,Path.Combine(folder,$"de-Document-CompactHeader-{scale*100:0}.png"),scale);
                window.Width=960;await Capture.Save(window,Path.Combine(folder,language+"-Document-CompactHeader-minimum.png"));
            }
            finally{window.Close();}
        }
        foreach(var language in new[]{"de","fr","en"})
        {
            L.Set(language);
            foreach(var view in new[]{"Preview","Validation","History"})
            {
                FrameworkElement content=view switch{"Preview"=>DocumentPresentation.Invoice(detail),"Validation"=>DocumentPresentation.Validation(report,doc.Environment),_=>DocumentPresentation.History(history)};
                var dialog=new DialogWindow{Title="PREVIEW · "+L.Text(view),Width=1120,Height=850,Content=content};dialog.Show();
                try{foreach(var scale in new[]{1d,1.25,1.5,2d})await Capture.Save(dialog,Path.Combine(folder,$"{language}-Document-{view}-{scale*100:0}.png"),scale);}
                finally{dialog.Close();}
            }
        }
        L.Set("de");
        foreach(var state in Enum.GetValues<Peppol.Contracts.DocumentState>())
        {
            var colors=DocumentPresentation.Palette(state);if(Contrast(Ui.Color(colors.Foreground),Ui.Color(colors.Background))<4.5)throw new InvalidOperationException("Status contrast failed: "+state);
        }
        var failure="""[{"Valid":false,"RuleVersion":"Peppol BIS Billing 3.0.21","Issues":[{"Severity":"ERROR","Code":"BR-TEST","Message":"Example only: a required reference is missing.","Location":"/Invoice/cbc:BuyerReference"}]}]""";
        foreach(var pair in new[]{("ValidationFailed",DocumentPresentation.Validation(failure,doc.Environment)),("PreviewUnavailable",DocumentPresentation.Invoice(detail with{Invoice=null})),("ValidationEmpty",DocumentPresentation.Validation("",doc.Environment))})
        {var dialog=new DialogWindow{Title="PREVIEW · "+pair.Item1,Width=1000,Height=740,Content=pair.Item2};dialog.Show();try{await Capture.Save(dialog,Path.Combine(folder,"de-Document-"+pair.Item1+".png"));}finally{dialog.Close();}}
        checks.Add("PASS: structured invoice, two validation targets and history renders in German/French/English at 100/125/150/200%; invalid and unavailable reports remain accessible; all status badge text contrasts exceed 4.5:1");
    }
    private static async Task VerifyDirectory(List<string> checks)
    {
        void Check(string label, bool condition)
        {
            if (!condition) throw new InvalidOperationException(label);
            checks.Add("PASS: " + label);
        }
        const string fixture = """
        {"total-result-count":43,"used-result-count":2,"result-page-index":0,"matches":[
          {"participantID":{"scheme":"iso6523-actorid-upis","value":"9938:LU00000000"},
           "docTypes":[{"value":"Invoice##test"}],"entities":[
             {"name":[{"name":"Example & Partners","language":"en"},{"name":"Beispiel","language":"de"}],"countryCode":"LU","geoInfo":"Luxembourg","website":["https://example.invalid"],"additionalInfo":"Demo"},
             {"name":[{"name":"Second entity"}],"countryCode":"BE"}]}]}
        """;
        var parsed = DirectoryClient.Parse(fixture, 0);
        var billing=DirectoryDocumentType.Parse("urn:oasis:names:specification:ubl:schema:xsd:Invoice-2::Invoice##urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0::2.1");
        Check("directory decodes invoice type, billing specification and UBL version",billing.Name==L.Text("Invoice")&&billing.Profile=="Peppol BIS Billing 3.0"&&billing.Format=="UBL"&&billing.Version=="2.1");
        var credit=DirectoryDocumentType.Parse(billing.Raw.Replace("Invoice","CreditNote"));
        Check("directory distinguishes credit notes and preserves exact source",credit.Name==L.Text("CreditNote")&&credit.Raw.Contains("CreditNote##"));
        var unknown=DirectoryDocumentType.Parse("new-provider-type");var custom=DirectoryDocumentType.Parse(billing.Raw.Replace("billing:3.0","billing:9.9"));
        Check("unknown document types remain visible without inventing a profile",unknown.Raw=="new-provider-type"&&unknown.Profile==""&&custom.Profile==""&&custom.Customization.Contains("9.9"));
        Check("directory retains structured websites, optional location and additional information",parsed.Entries[0].Websites!.Single()=="https://example.invalid"&&parsed.Entries[0].AdditionalInfo=="Demo"&&parsed.Entries[1].Location==""&&parsed.Entries[1].Websites!.Count==0);
        Check("directory parses multilingual names, grouped entities, document types and optional fields", parsed.Total == 43 && parsed.Used == 2 && parsed.Entries.Count == 2 && parsed.Entries[0].Name.Contains("Beispiel") && parsed.Entries[0].Details.Contains("Invoice##test"));
        var query = new DirectoryQuery("Example & Partners", "9938:LU00000000", "lu", false);
        var uri = query.SearchUri();
        Check("directory safely encodes combined filters and the exact participant scheme", uri.Host == "directory.peppol.eu" && uri.Query.Contains("Example%20%26%20Partners") && uri.Query.Contains("iso6523-actorid-upis%3A%3A9938%3ALU00000000") && uri.Query.Contains("country=LU"));
        Check("test directory uses its own host and browser links retain the selected source", (query with { Test = true }).SearchUri().Host == "test-directory.peppol.eu" && (query with { Test = true }).BrowserUri("9938:LU00000000").Host == "test-directory.peppol.eu");
        foreach (var invalid in new[] { new DirectoryQuery("", "", "", false), query with { Page = 50 }, query with { Name = "ab" }, query with { Country = "LUX" } })
        {
            var rejected = false;
            try { invalid.SearchUri(); } catch (ArgumentException) { rejected = true; }
            Check("directory rejects invalid query " + invalid, rejected);
        }
        using var http = new HttpClient(new VerificationHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") })));
        var empty = await new DirectoryClient(http).Search(query, CancellationToken.None);
        Check("directory treats the documented empty HTTP 200 body as no matches", empty.Total == 0 && empty.Entries.Count == 0);
        using var limited = new HttpClient(new VerificationHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests))));
        var rateLimited = false;
        try { await new DirectoryClient(limited).Search(query, CancellationToken.None); } catch (HttpRequestException ex) { rateLimited = ex.Message == L.Text("DirectoryRateLimited"); }
        Check("directory reports rate limiting without treating it as recipient absence", rateLimited);
        var started = new TaskCompletionSource();
        var response = new TaskCompletionSource<HttpResponseMessage>();
        using var delayed = new HttpClient(new VerificationHandler(_ => { started.SetResult(); return response.Task; }));
        var page = new DirectoryPage(new DirectoryClient(delayed));
        page.Company.Text = "Example";
        var pending = page.Search(0);
        await started.Task;
        page.Company.Text = "Changed";
        response.SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(fixture) });
        await pending;
        Check("directory discards an old response after filters change", page.Results.Items.Count == 0 && page.Company.Text == "Changed");
        var partners = new PartnersPage();
        partners.Search.Text = "retained filter";
        partners.Tabs.SelectedIndex = 1;
        partners.Directory.Country.Text = "LU";
        partners.Tabs.SelectedIndex = 0;
        Check("directory and archive tabs preserve separate filters", partners.Search.Text == "retained filter" && partners.Directory.Country.Text == "LU" && !partners.DirectorySelected);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent){for(var i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var descendant in Descendants(child))yield return descendant;}}
    private static double Contrast(Brush a,Brush b){static double L(Brush brush){var c=((SolidColorBrush)brush).Color;static double S(byte v){var x=v/255d;return x<=0.04045?x/12.92:Math.Pow((x+0.055)/1.055,2.4);}return .2126*S(c.R)+.7152*S(c.G)+.0722*S(c.B);}var x=L(a);var y=L(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
}
