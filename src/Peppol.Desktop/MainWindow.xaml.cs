using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Peppol.Contracts;
namespace Peppol.Desktop;

public partial class MainWindow:ChromeWindow
{
    private bool standardView;private bool AdminView=>session?.IsAdmin==true&&!standardView;private CheckBox? viewToggle;private ApiClient? api;private SessionInfo? session;private string page="Overview";private bool initialized;private bool busy;private long requestVersion;
    private readonly Dictionary<string,UserControl> pages=[];private readonly Dictionary<string,Button> navigation=[];
    private readonly System.Windows.Threading.DispatcherTimer debounce=new(){Interval=TimeSpan.FromMilliseconds(400)};
    private readonly System.Windows.Threading.DispatcherTimer refresh=new(){Interval=TimeSpan.FromSeconds(15)};
    private bool reviewingUploads;
    public MainWindow()
    {
        var preferences=Preferences.Load();Theme.Apply(preferences.Appearance=="dark");L.Set(preferences.Language);InitializeComponent();NightModeToggle.IsChecked=LoginNightModeToggle.IsChecked=Theme.IsDark;ServerAddress.Text=preferences.Server;LanguageBox.SelectedIndex=preferences.Language=="fr"?0:preferences.Language=="en"?2:1;initialized=true;BuildPages();
        debounce.Tick+=async(_,_)=>{debounce.Stop();await Refresh();};refresh.Tick+=async(_,_)=>{if(!busy&&!reviewingUploads&&api!=null)await Refresh();};Closed+=(_,_)=>{refresh.Stop();debounce.Stop();requestVersion++;api?.Dispose();};
    }
    private void LanguageChanged(object sender,SelectionChangedEventArgs e){if(!initialized)return;L.Set(LanguageBox.SelectedIndex==0?"fr":LanguageBox.SelectedIndex==2?"en":"de");BuildPages();}
    private void NightModeClick(object sender,RoutedEventArgs e)
    {
        var dark=(sender as CheckBox)?.IsChecked==true;
        try{var preferences=Preferences.Load();(preferences with{Appearance=dark?"dark":"light"}).Save();ApplyNightMode(dark);}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){Prompt.Show(this,ex.Message);}
        NightModeToggle.IsChecked=LoginNightModeToggle.IsChecked=Theme.IsDark;
    }
    private void ApplyNightMode(bool dark){Theme.Apply(dark);NightModeToggle.IsChecked=LoginNightModeToggle.IsChecked=Theme.IsDark;}
    internal async Task VerifyThemeState()
    {
        var archive=(ArchivePage)pages["Archive"];archive.Search.Text="unsaved theme filter";debounce.Stop();var instance=pages["Archive"];var previous=standardView;
        var settings=new SettingsPage(null,PreviewData.Settings());
        ApplyNightMode(true);await Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if(!ReferenceEquals(instance,pages["Archive"])||archive.Search.Text!="unsaved theme filter"||standardView!=previous||NightModeToggle.IsChecked!=true||LoginNightModeToggle.IsChecked!=true)throw new InvalidOperationException("Theme switch changed page state or view permissions.");
        var ink=(SolidColorBrush)Ui.Brush("Ink");if(ink.Color!=Theme.Resolve("#19243A",true)||ink.CanFreeze)throw new InvalidOperationException("Theme brush did not update live.");
        if(((SolidColorBrush)NightModeToggle.Foreground).Color!=ink.Color||viewToggle!=null&&((SolidColorBrush)viewToggle.Foreground).Color!=ink.Color)throw new InvalidOperationException("Toggle text did not follow the night palette.");
        ApplyNightMode(false);await Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        if(ink.Color!=Theme.Resolve("#19243A",false))throw new InvalidOperationException("Theme did not restore the original live brush.");
        settings.VerifyDiagnosticControls();
    }
    internal async Task VerifyBlockedLogin(string folder,string language)
    {
        L.Set(language);var preferenceBefore=File.Exists(Preferences.FilePath)?File.ReadAllText(Preferences.FilePath):null;
        ServerAddress.Text="https://unapproved-review-host.invalid";Workspace.Visibility=Visibility.Collapsed;LoginPanel.Visibility=Visibility.Visible;
        LoginClick(this,new RoutedEventArgs());
        if(api!=null||session!=null||!LoginButton.IsEnabled||LoginStatus.Text!=L.Text("ServerNotApproved"))throw new InvalidOperationException("Unapproved login did not fail closed.");
        var preferenceAfter=File.Exists(Preferences.FilePath)?File.ReadAllText(Preferences.FilePath):null;if(preferenceBefore!=preferenceAfter)throw new InvalidOperationException("Rejected login changed saved preferences.");
        await Capture.Save(this,Path.Combine(folder,language+"-Login-blocked-origin.png"));
    }
    private void BuildPages()
    {
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(L.Language=="de"?"de-DE":L.Language=="fr"?"fr-FR":"en-GB");LoginButton.Content=Ui.ActionContent("WindowsLogin","Shield");RefreshButton.Content=Ui.ActionContent("Refresh","Refresh");LogoutButton.Content=Ui.ActionContent("SignOut","SignOut");pages.Clear();navigation.Clear();Navigation.Children.Clear();
        var dashboard=new DashboardPage();dashboard.NavigateRequested=destination=>_ = Navigate(destination);dashboard.OpenRequested=OpenDocument;pages["Overview"]=dashboard;
        foreach(var documents in new DocumentsPage[]{new SendPage(),new OutboxPage(),new InboxPage(),new ArchivePage()})
        {
            documents.FiltersChanged=()=>{if(pages.GetValueOrDefault(page)==documents){requestVersion++;debounce.Stop();debounce.Start();}};documents.PreviousRequested=()=>{documents.Offset=Math.Max(0,documents.Offset-100);_ = Refresh();};documents.NextRequested=()=>{documents.Offset+=100;_ = Refresh();};documents.OpenRequested=row=>OpenDocument(row.Id);pages[documents.PageKey]=documents;
        }
        ((SendPage)pages["Send"]).ImportRequested=files=>_ = Import(files);
        var partners=new PartnersPage();partners.Changed=()=>{if(page=="Partners"){requestVersion++;debounce.Stop();debounce.Start();}};partners.OpenRequested=OpenDocument;pages["Partners"]=partners;
        var logs=new LogsPage();logs.Changed=()=>{if(page=="Logs"){requestVersion++;debounce.Stop();debounce.Start();}};logs.OpenRequested=OpenDocument;pages["Logs"]=logs;
        foreach(var item in new[]{("Overview","Overview","Dashboard"),("Send","NavSend","Send"),("Outbox","Outbox","Send"),("Inbox","Inbox","Inbox"),("Partners","Partners","User"),("Archive","Archive","Archive"),("Settings","Settings","Settings"),("Logs","Logs","Shield")})
        {
            var key=item.Item1;var button=Ui.Button(item.Item2,()=>_ = Navigate(key),false,item.Item3);button.Style=(Style)FindResource("Navigation");button.Visibility=(key is "Settings" or "Logs")&&!AdminView?Visibility.Collapsed:Visibility.Visible;navigation[key]=button;Navigation.Children.Add(button);
        }
        viewToggle=new CheckBox{Style=(Style)FindResource("Switch"),Content=L.Text("AdminViewToggle"),FontSize=11,Margin=new Thickness(0,16,0,0)};viewToggle.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("AdminViewToggle"));viewToggle.Click+=async(_,_)=>{await ToggleView();UpdateViewMode();};ViewModeSlot.Content=viewToggle;UpdateViewMode();
        SetPage();
    }
    private void UpdateViewMode()
    {
        if(session?.IsAdmin!=true)standardView=false;
        if(viewToggle!=null){viewToggle.Visibility=session?.IsAdmin==true?Visibility.Visible:Visibility.Collapsed;viewToggle.Content=L.Text("AdminViewToggle");viewToggle.IsChecked=AdminView;viewToggle.ToolTip=L.Text("StandardViewHint");}
        Role.Text=L.Text(standardView?"StandardViewActive":session?.IsAdmin==true?"Administrator":"User");Role.ToolTip=standardView?L.Text("StandardViewHint"):null;
        foreach(var key in new[]{"Settings","Logs"})if(navigation.TryGetValue(key,out var item))item.Visibility=AdminView?Visibility.Visible:Visibility.Collapsed;
    }
    private async Task ToggleView()
    {
        if(session?.IsAdmin!=true||busy)return;
        standardView=!standardView;requestVersion++;debounce.Stop();RefreshButton.IsEnabled=true;UpdateViewMode();
        if(page is "Settings" or "Logs")await Navigate("Overview");else await Refresh();
    }
    private async void LoginClick(object sender,RoutedEventArgs e)
    {
        LoginButton.IsEnabled=false;LoginProgress.Visibility=Visibility.Visible;LoginStatus.Text=L.Text("Connecting");
        try
        {
            api?.Dispose();api=new ApiClient(ServerAddress.Text.Trim());session=await api.Get<SessionInfo>("session");new Preferences(ServerAddress.Text.Trim(),L.Language,Theme.IsDark?"dark":"light").Save();Account.Text=session.Name;Account.ToolTip=session.Name;Role.Text=L.Text(session.IsAdmin?"Administrator":"User");Workspace.Visibility=Visibility.Visible;LoginPanel.Visibility=Visibility.Collapsed;LoginStatus.Text="";BuildPages();await Navigate("Overview");refresh.Start();
        }
        catch(Exception ex){LoginStatus.Text=ex.Message;api?.Dispose();api=null;session=null;Workspace.Visibility=Visibility.Collapsed;LoginPanel.Visibility=Visibility.Visible;}
        finally{LoginButton.IsEnabled=true;LoginProgress.Visibility=Visibility.Collapsed;}
    }
    private void SignOut(object sender,RoutedEventArgs e){standardView=false;requestVersion++;refresh.Stop();debounce.Stop();api?.Dispose();api=null;session=null;page="Overview";Workspace.Visibility=Visibility.Collapsed;LoginPanel.Visibility=Visibility.Visible;BuildPages();}
    private async Task Navigate(string destination)
    {
        requestVersion++;debounce.Stop();var category=destination;destination=category is "pending"?"Outbox":category is "received"?"Inbox":category is "delivered" or "attention"?"Archive":destination;
        if((destination is "Settings" or "Logs")&&!AdminView)return;
        page=destination;
        if(category!=destination&&pages.GetValueOrDefault(destination) is DocumentsPage documents)
        {
            documents.Reset();documents.Category=category is "received" or "delivered"?category+"-recent":category;
        }
        SetPage();await Refresh();
    }
    private void SetPage()
    {
        PageTitle.Text=L.Text(page=="Send"?"SendDocuments":page);PageSubtitle.Text=L.Text("Subtitle."+page);foreach(var entry in navigation)entry.Value.Tag=entry.Key==page?"Selected":"";
        PageHost.Content=pages.GetValueOrDefault(page);Notice.Visibility=Visibility.Collapsed;SetEnvironment();
    }
    private void SetEnvironment(){var test=session?.Environment!=DeliveryEnvironment.Live;EnvironmentLabel.Text=L.Text(test&&session?.RecipientSimulation==true?"SimulationBadge":test?"TestBadge":"LiveBadge");EnvironmentBadge.Background=Ui.Color(test?"#FFF0D2":"#FDE8E9");EnvironmentBadge.ToolTip=L.Text(test&&session?.RecipientSimulation==true?"SimulationSettingsHint":test?"TestBanner":"LiveBanner");}
    private async void RefreshClick(object sender,RoutedEventArgs e)=>await Refresh();
    private async Task Refresh()
    {
        if(api==null||busy)return;var client=api;var version=++requestVersion;var selectedPage=page;var target=pages.GetValueOrDefault(page);string? query=null;
        if(target is DocumentsPage documents){if(!documents.ValidDates){ShowNotice(L.Text("InvalidDateRange"));RefreshButton.IsEnabled=true;return;}query=documents.Query();}
        RefreshButton.IsEnabled=false;Status.Text=L.Text("Working");
        IReadOnlyList<DocumentView>? uploadDocuments=null;
        try
        {
            var current=await client.Get<SessionInfo>("session");if(version!=requestVersion||api!=client)return;
            if(session!=null&&session.Environment!=current.Environment){session=current;pages.Remove("Settings");var batch=(SendPage)pages["Send"];batch.Uploads.Clear();batch.UploadList.Visibility=Visibility.Collapsed;((PartnersPage)pages["Partners"]).ResetEnvironment();requestVersion++;SetPage();await Refresh();ShowNotice(L.Text("EnvironmentChanged"));return;}
            session=current;UpdateViewMode();navigation["Settings"].Visibility=navigation["Logs"].Visibility=AdminView?Visibility.Visible:Visibility.Collapsed;SetEnvironment();
            if(selectedPage=="Overview")
            {var result=await client.Get<DashboardView>("dashboard");if(version!=requestVersion||page!=selectedPage)return;((DashboardPage)target!).Show(result);}
            else if(target is DocumentsPage list)
            {var result=await client.Get<DocumentPage>(query!);if(version!=requestVersion||page!=selectedPage)return;if(result.Items.Count==0&&result.Skip>0){list.Offset=result.TotalCount==0?0:((result.TotalCount-1)/result.Take)*result.Take;await Refresh();return;}list.Show(result);if(selectedPage=="Send"){uploadDocuments=result.Items;UpdateUploads((SendPage)list,result.Items);}}
            else if(target is PartnersPage partners)
            {
                if(partners.DirectorySelected){/* Directory searches are explicit public requests from the directory tab. */}
                else if(partners.Identifier==null){var result=await client.Get<PartnerPage>(partners.Query());if(version!=requestVersion||page!=selectedPage||partners.DirectorySelected)return;partners.Show(result);}
                else{if(!partners.Documents.ValidDates){ShowNotice(L.Text("InvalidDateRange"));return;}var identifier=partners.Identifier;var documentsQuery=partners.Documents.Query();var partner=await client.Get<PartnerView>("partners/detail?identifier="+Uri.EscapeDataString(identifier));var partnerDocuments=await client.Get<DocumentPage>(documentsQuery);if(version!=requestVersion||page!=selectedPage||partners.Identifier!=identifier)return;partners.ShowDetail(partner,partnerDocuments,AdminView,client,current.Environment);}
            }
            else if(target is LogsPage logPage)
            {
                if(!logPage.JobsSelected&&!logPage.ValidDates){ShowNotice(L.Text("LogDateRange"));return;}
                var logQuery=logPage.JobsSelected?"?skip=0":logPage.LogQuery();var jobQuery=logPage.JobQuery();var logTask=client.Get<OperationalLogPage>("admin/logs"+logQuery);var jobTask=client.Get<ProcessingJobPage>("admin/processing/jobs"+jobQuery);await Task.WhenAll(logTask,jobTask);if(version!=requestVersion||page!=selectedPage)return;logPage.Show(await logTask,await jobTask,client);
            }
            else if(selectedPage=="Settings")
            {
                if(!pages.TryGetValue("Settings",out var settingsPage)){var settings=await client.Get<Dictionary<string,string>>("admin/settings");if(version!=requestVersion||page!=selectedPage)return;settingsPage=new SettingsPage(client,settings);pages["Settings"]=settingsPage;}PageHost.Content=settingsPage;
            }
            if(version!=requestVersion)return;Notice.Visibility=Visibility.Collapsed;Status.Text=L.Text("Connected");Status.ToolTip=L.Text("ConnectedServerVersion")+" · "+(string.IsNullOrWhiteSpace(current.ServerVersion)?L.Text("UnknownServerVersion"):current.ServerVersion);ConnectionDot.Fill=Ui.Color("#238761");LastRefresh.Text=L.Text("UpdatedAt")+" "+DateTime.Now.ToString("t",ModernDatePicker.Culture(L.Language));
            await ReviewValidatedUploads(client,current.Environment,uploadDocuments);
        }
        catch(Exception ex){if(version==requestVersion){ShowNotice(ex.Message);Status.Text=L.Text("ConnectionProblem");ConnectionDot.Fill=Ui.Color("#C26926");}}
        finally{if(version==requestVersion)RefreshButton.IsEnabled=true;}
    }
    private void ShowNotice(string message){NoticeText.Text=message;Notice.Visibility=Visibility.Visible;}
    private async Task Import(string[] files)
    {
        if(api==null||busy||page!="Send")return;var send=(SendPage)pages["Send"];var importClient=api;var importEnvironment=session!.Environment;
        try{if(files.Length==0||files.Length>25||send.Uploads.Count+files.Length>100||files.Any(x=>!x.EndsWith(".xml",StringComparison.OrdinalIgnoreCase)||!File.Exists(x)||new FileInfo(x).Length>25_000_000)){ShowNotice(L.Text("ImportLimit"));return;}}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){ShowNotice(L.Text("DropUnavailable"));return;}
        busy=true;send.Choose.IsEnabled=false;send.UploadList.Visibility=Visibility.Visible;requestVersion++;
        try
        {
            foreach(var file in files)
            {
                if(api!=importClient)break;var row=new UploadRow(Path.GetFileName(file)){Message=L.Text("Uploading")};send.Uploads.Add(row);send.UploadList.Items.Refresh();
                try{var result=(await importClient.Import([file],importEnvironment)).Single();row.DocumentId=result.Id;row.AwaitingCorrectionReview=!result.Duplicate;row.Message=L.Text(result.Duplicate?"DuplicateUpload":"ValidationQueued");}catch(Exception ex){row.Message=ex.Message;}send.UploadList.Items.Refresh();
            }
        }
        finally{busy=false;send.Choose.IsEnabled=true;await Refresh();}
    }
    private static void UpdateUploads(SendPage send,IReadOnlyList<DocumentView> documents){foreach(var upload in send.Uploads){var doc=documents.FirstOrDefault(x=>x.Id==upload.DocumentId);if(doc!=null)upload.Message=doc.ProcessingStatus.Length>0?L.Text(doc.ProcessingStatus):L.State(doc.State);}send.UploadList.Items.Refresh();}

    private async Task ReviewValidatedUploads(ApiClient client,DeliveryEnvironment environment,IReadOnlyList<DocumentView>? documents)
    {
        if(reviewingUploads)return;
        var send=(SendPage)pages["Send"];
        var pending=send.Uploads.Where(upload=>upload.AwaitingCorrectionReview&&upload.DocumentId.HasValue).ToArray();
        refresh.Interval=TimeSpan.FromSeconds(pending.Length>0?5:15);
        bool CanOffer()=>api==client&&session?.Environment==environment&&pages["Send"]==send&&IsActive&&!busy;
        if(pending.Length==0||!CanOffer())return;

        reviewingUploads=true;
        try
        {
            documents??=(await client.Get<DocumentPage>("documents/page?direction=Outgoing&ids="+string.Join(",",pending.Select(upload=>upload.DocumentId!.Value).Distinct()))).Items;
            var byId=documents.ToDictionary(document=>document.Id);
            foreach(var upload in pending)
            {
                if(!CanOffer())break;
                if(!send.Uploads.Contains(upload))continue;
                var id=upload.DocumentId!.Value;
                if(client.XmlCorrections.WasReviewed(id)||!byId.TryGetValue(id,out var document)||!DocumentWindow.ShowsXmlRepair(document.State))
                {
                    upload.AwaitingCorrectionReview=false;
                    continue;
                }
                if(document.State==DocumentState.Imported)
                {
                    if(document.ProcessingStatus is "ValidationFailed" or "ValidationMissingJob")upload.AwaitingCorrectionReview=false;
                    continue;
                }

                var detail=await client.Get<DocumentDetail>($"documents/{id}");
                if(detail.ValidationPending==true||detail.Document.State==DocumentState.Imported)continue;
                if(!detail.CanRepairXml)
                {
                    upload.AwaitingCorrectionReview=false;
                    continue;
                }

                var message=await client.XmlCorrections.Review(client,this,detail.Document,()=>CanOffer()&&send.Uploads.Contains(upload));
                upload.AwaitingCorrectionReview=!client.XmlCorrections.WasReviewed(id);
                if(message!=null&&CanOffer())
                {
                    upload.Message=message;
                    send.UploadList.Items.Refresh();
                    ShowNotice(message);
                }
            }
        }
        catch(Exception ex){if(CanOffer())ShowNotice(ex.Message);}
        finally
        {
            reviewingUploads=false;
            refresh.Interval=TimeSpan.FromSeconds(send.Uploads.Any(upload=>upload.AwaitingCorrectionReview)?5:15);
        }
    }

    private void OpenDocument(Guid id){if(api==null||session==null)return;refresh.Stop();var dialog=new DocumentWindow(api,id,AdminView){Owner=this};dialog.LogsRequested=document=>{((LogsPage)pages["Logs"]).DocumentId=document;((LogsPage)pages["Logs"]).Offset=0;_ = Navigate("Logs");};dialog.ShowDialog();if(dialog.DocumentDeleted){var batch=(SendPage)pages["Send"];foreach(var upload in batch.Uploads.Where(x=>x.DocumentId==id).ToArray())batch.Uploads.Remove(upload);if(batch.Uploads.Count==0)batch.UploadList.Visibility=Visibility.Collapsed;}refresh.Start();_ = Refresh();}

    internal async Task VerifyUploadCorrectionReview()
    {
        var document=PreviewData.Documents(true).First(doc=>doc.Direction=="Outgoing");
        var ready=false;
        var reviewRequests=0;
        using var handler=new VerificationHandler(request=>
        {
            var view=document with{State=ready?DocumentState.Ready:DocumentState.Imported};
            var uri=request.RequestUri!;
            if(uri.AbsolutePath=="/api/documents/page"&&uri.Query.Contains(document.Id.ToString(),StringComparison.Ordinal))
                return Task.FromResult(VerificationHandler.Json(new DocumentPage([view],1,0,100,false)));
            if(uri.AbsolutePath==$"/api/documents/{document.Id}")
                return Task.FromResult(VerificationHandler.Json(new DocumentDetail(view,[],[],"","",CanRepairXml:ready,ValidationPending:!ready)));
            if(uri.AbsolutePath==$"/api/documents/{document.Id}/xml-corrections"&&request.Method==System.Net.Http.HttpMethod.Get)
            {
                reviewRequests++;
                return Task.FromResult(VerificationHandler.Json(new XmlCorrectionReview("source","",[])));
            }
            throw new InvalidOperationException("Unexpected request while checking the uploaded document.");
        });
        using var client=new ApiClient(new System.Net.Http.HttpClient(handler){BaseAddress=new Uri("https://example.test/")});
        api=client;
        session=new SessionInfo("Preview",false,document.Environment);
        var send=(SendPage)pages["Send"];
        var upload=new UploadRow("invoice.xml"){DocumentId=document.Id,AwaitingCorrectionReview=true};
        send.Uploads.Add(upload);
        page="Overview";
        Activate();
        try
        {
            await ReviewValidatedUploads(client,document.Environment,null);
            if(reviewRequests!=0||!upload.AwaitingCorrectionReview)
                throw new InvalidOperationException("A fresh upload was cleared or offered a review while validating.");
            ready=true;
            await ReviewValidatedUploads(client,document.Environment,null);
            if(reviewRequests!=1||upload.AwaitingCorrectionReview)
                throw new InvalidOperationException("The finished upload was not checked once for available repairs.");
        }
        finally{send.Uploads.Clear();refresh.Interval=TimeSpan.FromSeconds(15);api=null;session=null;}
    }

    internal async Task VerifyNavigationAndResponses()
    {
        void Check(bool condition){if(!condition)throw new InvalidOperationException("Navigation/response verification failed.");}
        session=new SessionInfo("Preview",false,DeliveryEnvironment.Test);BuildPages();Check(navigation["Logs"].Visibility==Visibility.Collapsed);var before=page;await Navigate("Logs");Check(page==before);session=new SessionInfo("Preview",true,DeliveryEnvironment.Test);BuildPages();
        Check(pages["Logs"] is LogsPage&&navigation["Logs"].Visibility==Visibility.Visible&&pages["Overview"] is DashboardPage&&pages["Send"] is SendPage&&pages["Outbox"] is OutboxPage&&pages["Partners"] is PartnersPage&&pages["Inbox"] is InboxPage&&pages["Archive"] is ArchivePage);
        await ToggleView();Check(!AdminView&&standardView&&session.IsAdmin&&navigation["Logs"].Visibility==Visibility.Collapsed&&viewToggle?.Visibility==Visibility.Visible);var restrictedPage=page;await Navigate("Settings");Check(page==restrictedPage);await ToggleView();Check(AdminView&&navigation["Logs"].Visibility==Visibility.Visible);session=session with{IsAdmin=false};UpdateViewMode();await ToggleView();Check(!standardView&&viewToggle?.Visibility==Visibility.Collapsed);session=session with{IsAdmin=true};UpdateViewMode();
        var send=(SendPage)pages["Send"];Check(send.Query().Contains(Guid.Empty.ToString()));var batchId=Guid.NewGuid();send.Uploads.Add(new UploadRow("test.xml"){DocumentId=batchId});Check(send.Query().Contains(batchId.ToString())&&!send.Query().Contains("requiresPeppol"));await Navigate("Inbox");await Navigate("Send");Check(send.Uploads.Count==1);send.Uploads.Clear();
        var archive=(DocumentsPage)pages["Archive"];archive.Search.Text="saved filter";archive.FromDate.SelectedDate=new DateTime(2026,1,2);debounce.Stop();await Navigate("Inbox");await Navigate("Archive");Check(archive.Search.Text=="saved filter"&&archive.FromDate.SelectedDate==new DateTime(2026,1,2));
        await Navigate("attention");Check(page=="Archive"&&archive.Category=="attention"&&archive.Search.Text=="");await Navigate("pending");Check(page=="Outbox"&&((DocumentsPage)pages["Outbox"]).Category=="pending");
        archive.Reset();debounce.Stop();page="Archive";SetPage();var first=new TaskCompletionSource<System.Net.Http.HttpResponseMessage>();var requests=0;
        using var http=new System.Net.Http.HttpClient(new VerificationHandler(request=>
        {
            if(request.RequestUri!.AbsolutePath.EndsWith("session",StringComparison.Ordinal))return Task.FromResult(VerificationHandler.Json(session));
            if(++requests==1)return first.Task;
            var docs=PreviewData.Documents(true).Take(1).Select(x=>x with{Number="CURRENT"}).ToArray();return Task.FromResult(VerificationHandler.Json(new DocumentPage(docs,1,0,100,false)));
        })){BaseAddress=new Uri("https://preview.invalid/")};api=new ApiClient(http);
        var old=Refresh();Check(requests==1);archive.Search.Text="CURRENT";debounce.Stop();await Refresh();first.SetResult(VerificationHandler.Json(new DocumentPage(PreviewData.Documents(true),4,0,100,false)));await old;Check(((DocumentRow)archive.List.Items[0]).Number=="CURRENT");
        archive.List.SelectedIndex=0;Check(archive.Open.IsEnabled);archive.List.SelectedIndex=-1;Check(!archive.Open.IsEnabled);api.Dispose();api=null;
    }
    public async Task CapturePreview(string path,string language,string screen="Overview",bool populated=true,double scale=1)
    {
        NightModeToggle.IsChecked=LoginNightModeToggle.IsChecked=Theme.IsDark;
        L.Set(language);standardView=screen=="StandardView";session=new SessionInfo("DEMO\\vorschau",true,DeliveryEnvironment.Test,screen=="SettingsSimulation");BuildPages();Account.Text=session.Name;UpdateViewMode();LoginFootnote.Text=L.Text("PreviewOnly");Status.Text=L.Text("PreviewOnly");LastRefresh.Text=typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        var data=PreviewData.Documents(populated);if(screen=="Login"){Workspace.Visibility=Visibility.Collapsed;LoginPanel.Visibility=Visibility.Visible;ServerAddress.Text="https://peppol.internal.example";LanguageBox.SelectedIndex=language=="fr"?0:language=="en"?2:1;LoginStatus.Text=L.Text("PreviewOnly");}
        else
        {
            Workspace.Visibility=Visibility.Visible;LoginPanel.Visibility=Visibility.Collapsed;page=screen=="StandardView"?"Overview":screen=="LogEntries"?"Logs":screen is "PartnerDetail" or "Directory"?"Partners":screen is "SettingsWebhooks" or "SettingsCompany" or "SettingsEmail" or "SettingsDigiteal" or "SettingsSimulation"?"Settings":screen;SetPage();
            if(screen is "Overview" or "StandardView")((DashboardPage)pages["Overview"]).Show(PreviewData.Dashboard(data));
            else if(screen is "Settings" or "SettingsWebhooks" or "SettingsCompany" or "SettingsEmail" or "SettingsDigiteal" or "SettingsSimulation"){var values=PreviewData.Settings();if(screen=="SettingsSimulation")values["Test.SimulateRecipientMissing"]="true";if(populated){values["Smtp.Host"]="mail.company.example";values["Smtp.From"]="sender@company.example";values["Smtp.TestMailbox"]="test@company.example";}var settings=new SettingsPage(null,values);if(screen=="SettingsEmail"){settings.SelectEmailSection();if(populated)settings.PreviewDiagnostic();}if(screen=="SettingsCompany")settings.PreviewCompany(populated);if(screen=="SettingsWebhooks")settings.PreviewWebhooks(populated);if(screen=="SettingsDigiteal")settings.PreviewDigiteal(populated);if(screen=="SettingsSimulation")settings.PreviewSimulation();PageHost.Content=settings;}
            else if(screen is "Logs" or "LogEntries")
            {
                var logs=(LogsPage)pages["Logs"];if(screen=="LogEntries")logs.Tabs.SelectedIndex=0;var now=DateTimeOffset.UtcNow;var doc=Guid.Parse("11111111-1111-1111-1111-111111111111");var job=Guid.Parse("22222222-2222-2222-2222-222222222222");logs.Show(new OperationalLogPage(populated?[new OperationLog(Guid.NewGuid(),now,"Error","Worker","JobFailed","IOException: archive access denied (example diagnostic)",DeliveryEnvironment.Test,job,doc,"TEST-2026-0142")]:[],populated?1:0,0,100,false,now,new WorkerStatus("Idle",now,null,"","1.2.2","EXAMPLE-SERVER","","C:\\Apps\\Peppol\\Worker\\validation\\runtime\\bin\\java.exe","C:\\Apps\\Peppol\\Worker\\validation\\validator.jar",true,true),true),new ProcessingJobPage(populated?[new ProcessingJob(job,"Validate","Ready",2,now.AddMinutes(2),now.AddMinutes(-1),"IOException: archive access denied (example diagnostic)",doc,"TEST-2026-0142")]:[],populated?1:0,0,100,false),null);if(populated){if(logs.JobsSelected)logs.Jobs.SelectedIndex=0;else logs.Entries.SelectedIndex=0;}
            }
            else if(screen=="Directory"){var partners=(PartnersPage)pages["Partners"];partners.Tabs.SelectedIndex=1;partners.Directory.Preview(populated);}
            else if(screen is "Partners" or "PartnerDetail")
            {
                var partners=(PartnersPage)pages["Partners"];var rows=data.GroupBy(x=>x.Direction=="Outgoing"?x.Recipient:x.Sender).Select(g=>new PartnerView(g.Key,g.First().Party,g.Count(x=>x.Direction=="Outgoing"),g.Count(x=>x.Direction=="Incoming"),g.Count(x=>x.State==DocumentState.Ready),g.Count(x=>x.State==DocumentState.Invalid),DateTimeOffset.UtcNow,false)).ToArray();partners.Show(new PartnerPage(rows,rows.Length,0,100,false));
                if(screen=="PartnerDetail"){var partner=rows.FirstOrDefault()??new PartnerView("9938:LU00000000","Beispielfirma",0,0,0,0,DateTimeOffset.UtcNow,false);partners.Select(partner.Identifier);var docs=data.Where(x=>(x.Direction=="Outgoing"?x.Recipient:x.Sender)==partner.Identifier).ToArray();partners.ShowDetail(partner,new DocumentPage(docs,docs.Length,0,100,false),true,null);}
            }
            else if(pages.GetValueOrDefault(screen) is DocumentsPage list){var rows=data.Where(x=>screen is "Send" or "Outbox"?x.Direction=="Outgoing":screen=="Inbox"?x.Direction=="Incoming":true).ToArray();if(list is SendPage batch)foreach(var row in rows)batch.Uploads.Add(new UploadRow(row.Number+".xml"){DocumentId=row.Id,Message=L.State(row.State)});list.Show(new DocumentPage(rows,rows.Length,0,100,false));}
        }
        await Capture.Save(this,path,scale);
    }
}
