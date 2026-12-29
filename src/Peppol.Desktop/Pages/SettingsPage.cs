using System.Windows;
using System.Windows.Controls;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class SettingsPage:UserControl
{
    private readonly TabControl tabs=new();public void SelectEmailSection()=>tabs.SelectedIndex=3;
    private readonly Button testDigiteal;
    private readonly Button saveSettings;
    private readonly Button configureWebhooks;
    private readonly Button checkWebhooks;
    private readonly Button checkCompany;
    private readonly Button registerCompany;
    private readonly Button updateCompany;
    private readonly TextBlock companyStatus=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,10,0,15)};
    private readonly TextBlock webhookStatus=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,10,0,15)};
    private readonly ProgressBar companyProgress=new(){Height=3,IsIndeterminate=true,Visibility=Visibility.Collapsed,Margin=new Thickness(0,5,0,10)};
    private CompanyRegistration? registration;
    private Guid companyRequestId;
    private Guid? companyOperationId;
    private bool companyPending;
    private bool companyLoaded;
    private long settingsRevision;
    private DeliveryEnvironment savedEnvironment;
    private bool working;
    private readonly TextBlock digitealResult=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,12)};
    private readonly TextBlock testPasswordStatus=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,10)};
    private readonly Button testEmail;private readonly TextBlock emailResult=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,12),Foreground=Ui.Brush("Muted")};private bool dirty;private Guid requestId;private Guid? testId;private bool testing;private string testState="";private readonly System.Windows.Threading.DispatcherTimer poll=new(){Interval=TimeSpan.FromSeconds(2)};
    private readonly Dictionary<string,Control> fields=[];private readonly ApiClient? api;private readonly TextBlock result=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,10)};private readonly WrapPanel commands=new();private readonly ComboBox environment=new();private readonly CheckBox liveEnabled=new(){Style=(Style)Application.Current.FindResource("Switch"),Content=L.Text("Live.Enabled")};
    public SettingsPage(ApiClient? client,Dictionary<string,string> values)
    {
        api=client;savedEnvironment=values.GetValueOrDefault("Environment")=="Live"?DeliveryEnvironment.Live:DeliveryEnvironment.Test;var dock=new DockPanel();Content=dock;
        var footer=new StackPanel{Margin=new Thickness(0,16,0,0)};footer.Children.Add(result);footer.Children.Add(commands);DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);saveSettings=Ui.Button("Save",async()=>await Run(Save),true,"Save");commands.Children.Add(saveSettings);commands.Children.Add(Ui.Button("Health",async()=>await Run(Health),false,"Shield"));
        dock.Children.Add(tabs);
        StackPanel Section(string title,string hint)
        {
            var panel=new StackPanel{Margin=new Thickness(23)};System.Windows.Documents.TextElement.SetForeground(panel,Ui.Brush("Ink"));panel.Children.Add(new TextBlock{Text=L.Text(title),FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)});panel.Children.Add(new TextBlock{Text=L.Text(hint),Foreground=Ui.Brush("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,20)});tabs.Items.Add(new TabItem{Header=L.Text(title),Content=new Border{Background=Ui.Color("#FFFFFF"),CornerRadius=new CornerRadius(12),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),Child=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}});return panel;
        }
        void Field(Panel panel,string key)
        {
            Ui.Label(panel,key);var value=values.GetValueOrDefault(key)??"";if(key=="Company.ContactLanguage"&&value.Length==0)value="EN";Control input=key.EndsWith("Password",StringComparison.Ordinal)?new PasswordBox():new TextBox{Text=value};if(key=="Company.ContactLanguage"){var options=new[]{new FilterItem("EN","English"),new FilterItem("FR","Français"),new FilterItem("NL","Nederlands")};input=new ComboBox{ItemsSource=options,SelectedItem=options.FirstOrDefault(x=>x.Key==value)??options[0]};}input.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text(key));fields[key]=input;panel.Children.Add(input);
        }
        var company=Section("CompanySection","CompanyManagementHint");
        var companyActions=new WrapPanel();
        checkCompany=Ui.Button("CheckCompany",async()=>await Run(CheckCompany),false,"Search");
        registerCompany=Ui.Button("RegisterCompany",async()=>await Run(()=>StartCompany(false)),false,"User");
        updateCompany=Ui.Button("UpdateCompany",async()=>await Run(()=>StartCompany(true)),false,"Save");
        companyActions.Children.Add(checkCompany);companyActions.Children.Add(registerCompany);companyActions.Children.Add(updateCompany);
        company.Children.Add(companyActions);company.Children.Add(companyStatus);company.Children.Add(companyProgress);companyStatus.Text=L.Text("CompanyCheckFirst");
        foreach(var key in new[]{"Company.Name","Company.Street","Company.City","Company.PostalCode","Company.Identifier","Company.CountryCode","Company.Website","Company.ContactFirstName","Company.ContactLastName","Company.ContactEmail","Company.ContactPhone","Company.ContactLanguage","Company.AdditionalInfo"})Field(company,key);
        var test=Section("TestSection","TestSettingsHint");foreach(var key in new[]{"Test.Username","Test.Password"})Field(test,key);
        ShowTestPasswordStatus(values.GetValueOrDefault("Test.PasswordConfigured")=="True");test.Children.Add(testPasswordStatus);
        testDigiteal=Ui.Button("DigitealTestButton",async()=>await Run(CheckDigiteal),false,"Shield");testDigiteal.HorizontalAlignment=HorizontalAlignment.Left;test.Children.Add(testDigiteal);test.Children.Add(digitealResult);
        var simulation=new CheckBox{Style=(Style)Application.Current.FindResource("Switch"),Content=L.Text("Test.SimulateRecipientMissing"),IsChecked=values.GetValueOrDefault("Test.SimulateRecipientMissing")=="true",Margin=new Thickness(0,20,0,8)};fields["Test.SimulateRecipientMissing"]=simulation;test.Children.Add(simulation);test.Children.Add(new TextBlock{Text=L.Text("SimulationSettingsHint"),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,12)});
        var live=Section("LiveSection","LiveSettingsHint");liveEnabled.IsChecked=values.GetValueOrDefault("Live.Enabled")=="true";liveEnabled.IsEnabled=values.GetValueOrDefault("Server.LiveUnlocked")=="True";live.Children.Add(liveEnabled);Ui.Label(live,"Environment");environment.ItemsSource=new[]{new FilterItem("Test",L.Text("TestSection")),new FilterItem("Live",L.Text("LiveSection"))};environment.SelectedIndex=values.GetValueOrDefault("Environment")=="Live"?1:0;environment.Margin=new Thickness(0,5,0,16);live.Children.Add(environment);foreach(var key in new[]{"Live.Username","Live.Password"})Field(live,key);
        var email=Section("EmailSection","EmailSettingsHint");foreach(var key in new[]{"Smtp.Host","Smtp.Port","Smtp.Username","Smtp.Password","Smtp.From","Smtp.TestMailbox"})Field(email,key);
        var notificationPanel=new StackPanel{Margin=new Thickness(0,20,0,12)};notificationPanel.Children.Add(new TextBlock{Text=L.Text("InboxNotificationSettings"),FontSize=17,FontWeight=FontWeights.SemiBold});notificationPanel.Children.Add(new TextBlock{Text=L.Text("InboxNotificationSettingsHint"),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,8,0,10)});
        var notificationsEnabled=new CheckBox{Style=(Style)Application.Current.FindResource("Switch"),Content=L.Text("Notifications.InboxEnabled"),IsChecked=values.GetValueOrDefault("Notifications.InboxEnabled")=="true"};fields["Notifications.InboxEnabled"]=notificationsEnabled;notificationPanel.Children.Add(notificationsEnabled);
        Field(notificationPanel,"Notifications.Recipient");
        Ui.Label(notificationPanel,"Notifications.Language");var notificationLanguages=new[]{new FilterItem("de","Deutsch"),new FilterItem("fr","Français"),new FilterItem("en","English")};var notificationLanguage=new ComboBox{ItemsSource=notificationLanguages,SelectedItem=notificationLanguages.FirstOrDefault(x=>x.Key==values.GetValueOrDefault("Notifications.Language"))??notificationLanguages[0]};fields["Notifications.Language"]=notificationLanguage;notificationPanel.Children.Add(notificationLanguage);email.Children.Add(notificationPanel);
        testEmail=Ui.Button("TestEmail",async()=>await Run(StartTest),false,"Mail");email.Children.Insert(2,testEmail);email.Children.Insert(3,new TextBlock{Text=L.Text("TestEmailHint"),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted")});email.Children.Insert(4,emailResult);testEmail.HorizontalAlignment=HorizontalAlignment.Left;
        var webhooks=Section("WebhookSection","WebhookSettingsHint");foreach(var key in new[]{"Webhook.PublicBaseUrl","Test.WebhookUsername","Test.WebhookPassword","Live.WebhookUsername","Live.WebhookPassword"})Field(webhooks,key);
        var webhookActions=new WrapPanel{Margin=new Thickness(0,14,0,0)};configureWebhooks=Ui.Button("ConfigureWebhooks",async()=>await Run(Webhooks),false,"Link");checkWebhooks=Ui.Button("CheckWebhooks",async()=>await Run(CheckWebhooks),false,"Search");webhookActions.Children.Add(configureWebhooks);webhookActions.Children.Add(checkWebhooks);webhooks.Children.Add(webhookActions);webhooks.Children.Add(webhookStatus);
        var archive=Section("ArchiveSection","ArchiveSettingsHint");Field(archive,"Retention.Description");
        foreach(var field in fields.Values){if(field is TextBox text)text.TextChanged+=(_,_)=>MarkDirty();else if(field is PasswordBox password)password.PasswordChanged+=(_,_)=>MarkDirty();else if(field is ComboBox combo)combo.SelectionChanged+=(_,_)=>MarkDirty();else if(field is CheckBox check){check.Checked+=(_,_)=>MarkDirty();check.Unchecked+=(_,_)=>MarkDirty();}}environment.SelectionChanged+=(_,_)=>MarkDirty();liveEnabled.Checked+=(_,_)=>MarkDirty();liveEnabled.Unchecked+=(_,_)=>MarkDirty();
        poll.Tick+=async(_,_)=>{poll.Stop();await PollTest();await PollCompany();if((testing||companyPending)&&IsLoaded)poll.Start();};Unloaded+=(_,_)=>poll.Stop();Loaded+=async(_,_)=>{if(!companyLoaded&&api!=null){companyLoaded=true;try{var operation=await api.Get<CompanySetupOperation?>("admin/company/operations/latest");if(operation!=null)ShowCompanyOperation(operation);}catch(Exception ex){companyStatus.Text=ex.Message;}}if(testing||companyPending)poll.Start();};UpdateCompanyActions();
    }
    private void ShowTestPasswordStatus(bool configured)=>testPasswordStatus.Text=L.Text(configured?"DigitealTestPasswordSaved":"DigitealTestPasswordNotSaved");
    private void MarkDirty(){dirty=true;settingsRevision++;registration=null;testEmail.IsEnabled=false;testDigiteal.IsEnabled=false;emailResult.Text=digitealResult.Text=L.Text("SaveBeforeTest");companyStatus.Text=webhookStatus.Text=L.Text("CompanySaveFirst");UpdateCompanyActions();}
    private async Task CheckDigiteal()
    {
        if(dirty||api==null)return;
        digitealResult.Text=L.Text("Working");
        try{var check=await api.Post<DigitealTestResult>("admin/digiteal/test-access",new{});if(!dirty)digitealResult.Text=L.Text(check.Outcome)+(check.HttpStatus is int code?$" (HTTP {code})":"");}
        catch(Exception ex){if(!dirty)digitealResult.Text=ex.Message;}
        result.Text="";
    }
    private async Task StartTest()
    {
        if(dirty||testing||api==null)return;if(testState=="OutcomeUnknown"&&!Prompt.Confirm(Owner,L.Text("ConfirmNewTest")))return;
        testEmail.IsEnabled=false;if(requestId==Guid.Empty)requestId=Guid.NewGuid();
        try{var test=await api.Post<EmailTestView>("admin/email-tests",new StartEmailTest(requestId,Enum.Parse<DeliveryEnvironment>((environment.SelectedItem as FilterItem)?.Key??"Test")));testId=test.Id;ShowTest(test);if(testing)poll.Start();}finally{testEmail.IsEnabled=!dirty&&!testing;}
    }
    private async Task PollTest(){if(api==null||testId==null)return;try{ShowTest(await api.Get<EmailTestView>("admin/email-tests/"+testId));}catch(Exception ex){emailResult.Text=L.Text("DiagnosticRefreshError")+" "+ex.Message;}}
    private void ShowTest(EmailTestView test)
    {
        testing=test.CompletedUtc==null;testState=test.State;testEmail.IsEnabled=!dirty&&!testing;if(!testing){requestId=Guid.Empty;if(!companyPending)poll.Stop();}
        emailResult.Text=L.Text("Diagnostic."+test.State)+(test.Host.Length>0?$"\n{test.Host}:{test.Port}\n{test.Sender} → {test.Mailbox}":"")+(test.MessageId.Length>0?"\nMessage-ID: "+test.MessageId:"")+(test.Response.Length>0?"\n"+test.Response:"")+(test.Error.Length>0?"\n"+L.Text(test.Error):"");
    }
    internal void PreviewDiagnostic()=>ShowTest(new EmailTestView(Guid.Empty,DeliveryEnvironment.Test,"Accepted","mail.company.example",587,"sender@company.example","test@company.example","preview-only@company.example","250 Accepted — preview only","",DateTimeOffset.UtcNow,DateTimeOffset.UtcNow));
    internal void PreviewDigiteal(bool populated){tabs.SelectedIndex=1;ShowTestPasswordStatus(populated);if(populated)digitealResult.Text=L.Text("DigitealTestUnauthorized")+" (HTTP 401)";}
    internal void PreviewSimulation()=>tabs.SelectedIndex=1;
    internal void VerifyDiagnosticControls()
    {
        ShowTest(new EmailTestView(Guid.Empty,DeliveryEnvironment.Test,"Queued","",587,"","","","","",DateTimeOffset.UtcNow,null));if(testEmail.IsEnabled)throw new InvalidOperationException("Duplicate diagnostic action remained enabled.");PreviewDiagnostic();if(!testEmail.IsEnabled)throw new InvalidOperationException("Diagnostic action did not recover after completion.");((TextBox)fields["Smtp.Host"]).Text="edited.example";if(testEmail.IsEnabled||!emailResult.Text.Contains(L.Text("SaveBeforeTest"),StringComparison.Ordinal))throw new InvalidOperationException("Unsaved SMTP settings did not block testing.");
    }
    private Window Owner=>Window.GetWindow(this);
    private async Task Run(Func<Task> task){if(api==null){result.Text=L.Text("PreviewOnly");return;}if(working)return;working=true;commands.IsEnabled=false;testDigiteal.IsEnabled=false;UpdateCompanyActions();result.Text=L.Text("Working");try{await task();}catch(Exception ex){result.Text=ex.Message;}finally{working=false;commands.IsEnabled=true;testDigiteal.IsEnabled=!dirty;UpdateCompanyActions();}}
    private async Task Save()
    {
        if(companyPending)throw new InvalidOperationException(L.Text("CompanySetupPending"));var values=fields.ToDictionary(x=>x.Key,x=>x.Value switch{CheckBox check=>check.IsChecked==true?"true":"false",PasswordBox password=>password.Password,ComboBox combo=>(combo.SelectedItem as FilterItem)?.Key??"",TextBox text=>text.Text.Trim(),_=>""});values["Environment"]=(environment.SelectedItem as FilterItem)?.Key??"Test";values["Live.Enabled"]=liveEnabled.IsChecked==true?"true":"false";var live=values["Environment"]=="Live"||liveEnabled.IsChecked==true;if(live&&!Prompt.Confirm(Owner,L.Text("ConfirmLive")))return;await api!.Save(new SettingsUpdate(values,live));savedEnvironment=Enum.Parse<DeliveryEnvironment>(values["Environment"]);foreach(var password in fields.Values.OfType<PasswordBox>())password.Clear();if(!string.IsNullOrWhiteSpace(values["Test.Password"]))ShowTestPasswordStatus(true);dirty=false;registration=null;testEmail.IsEnabled=!testing;result.Text=L.Text("Saved");companyStatus.Text=L.Text("CompanyCheckFirst");webhookStatus.Text=digitealResult.Text="";if(!testing)emailResult.Text="";
    }
    private async Task Webhooks(){if(dirty)return;if(!Prompt.Confirm(Owner,L.Text("ConfirmWebhooks")+"\n"+savedEnvironment+" · "+((TextBox)fields["Webhook.PublicBaseUrl"]).Text.TrimEnd('/')+"/webhooks/"+savedEnvironment.ToString().ToLowerInvariant()))return;await api!.Post<Peppol.Contracts.ActionResult>("admin/webhooks/configure",new WebhookApproval(true,savedEnvironment));await CheckWebhooks();result.Text=L.Text("Saved");}
    private async Task CheckWebhooks(){if(dirty||api==null)return;var revision=settingsRevision;var status=await api.Get<WebhookStatus>("admin/webhooks/status");if(revision!=settingsRevision)return;if(status.Environment!=savedEnvironment)throw new InvalidOperationException(L.Text("EnvironmentChanged"));webhookStatus.Text=status.Environment+" · "+status.Login+"\n"+(status.Subscriptions.Count==0?L.Text("NoWebhooks"):string.Join("\n",status.Subscriptions.Select(x=>x.Type+"\n"+x.Url)));result.Text="";}

    private void UpdateCompanyActions()
    {
        var ready=!dirty&&!working&&!companyPending;
        checkCompany.IsEnabled=configureWebhooks.IsEnabled=checkWebhooks.IsEnabled=ready;
        registerCompany.IsEnabled=ready&&registration?.State=="CompanyNotRegistered";
        updateCompany.IsEnabled=ready&&registration?.State=="CompanyRegistered";
        saveSettings.IsEnabled=!working&&!companyPending;
    }
    private async Task CheckCompany()
    {
        if(dirty||api==null)return;
        var revision=settingsRevision;
        var check=await api.Get<CompanyRegistration>("admin/company/registration");
        if(revision!=settingsRevision)return;
        if(check.Environment!=savedEnvironment)throw new InvalidOperationException(L.Text("EnvironmentChanged"));
        registration=check;
        companyStatus.Text=L.Text(check.State)+" · "+check.Environment+" · "+check.Identifier+" (HTTP "+check.HttpStatus+")\n"+check.Details;
        result.Text="";
    }
    private async Task StartCompany(bool update)
    {
        if(dirty||companyPending||registration==null||api==null)return;
        var message=L.Text(update?"ConfirmCompanyUpdate":"ConfirmCompanyRegistration")+"\n"+registration.Environment+" · "+registration.Identifier+"\n"+((TextBox)fields["Company.Name"]).Text;
        if(!Prompt.Confirm(Owner,message))return;
        if(companyRequestId==Guid.Empty)companyRequestId=Guid.NewGuid();
        var operation=await api.Post<CompanySetupOperation>("admin/company/"+(update?"update":"register"),new CompanySetupRequest(companyRequestId,registration.Environment,true,registration.ProfileHash));
        ShowCompanyOperation(operation);if(companyPending)poll.Start();result.Text="";
    }
    private async Task PollCompany()
    {
        if(api==null||companyOperationId==null||!companyPending)return;
        try{ShowCompanyOperation(await api.Get<CompanySetupOperation>("admin/company/operations/"+companyOperationId));}
        catch(Exception ex){companyStatus.Text=L.Text("DiagnosticRefreshError")+" "+ex.Message;}
    }
    private void ShowCompanyOperation(CompanySetupOperation operation)
    {
        companyOperationId=operation.Id;companyPending=operation.State is "Queued" or "Checking" or "Submitting";
        companyProgress.Visibility=companyPending?Visibility.Visible:Visibility.Collapsed;
        companyStatus.Text=operation.Environment+" · "+L.Text("CompanyState."+operation.State)+"\n"+L.Text(operation.Message)+(operation.HttpStatus==null?"":" (HTTP "+operation.HttpStatus+")")+"\n"+operation.Details;
        if(!companyPending){companyRequestId=Guid.Empty;registration=null;if(!testing)poll.Stop();}
        UpdateCompanyActions();
    }
    internal void PreviewCompany(bool populated){tabs.SelectedIndex=0;if(populated){registration=new(DeliveryEnvironment.Test,"9938:LU00000101","CompanyRegistered",200,"Example Supplier","",DateTimeOffset.UtcNow,"preview");companyStatus.Text=L.Text("CompanyRegistered")+" · Test · 9938:LU00000101\nExample Supplier\nINVOICE · CREDIT_NOTE · INVOICE_RESPONSE · MLR";UpdateCompanyActions();}}
    internal void PreviewWebhooks(bool populated){tabs.SelectedIndex=4;if(populated)webhookStatus.Text="Test · demo-callback\nPEPPOL_DOCUMENT_RECEIVED\nhttps://peppol.internal.example/webhooks/test\nPEPPOL_SEND_PROCESSING_OUTCOME\nhttps://peppol.internal.example/webhooks/test";}
    internal void VerifyCompanyControls()
    {
        if(registerCompany.IsEnabled||updateCompany.IsEnabled)throw new InvalidOperationException("Company mutation must require a registration check.");
        registration=new(DeliveryEnvironment.Test,"9938:LU00000101","CompanyNotRegistered",404,"","",DateTimeOffset.UtcNow,"preview");UpdateCompanyActions();
        if(!registerCompany.IsEnabled||updateCompany.IsEnabled)throw new InvalidOperationException("Registration action must follow the checked provider state.");
        ShowCompanyOperation(new(Guid.NewGuid(),DeliveryEnvironment.Test,"RegisterCompany","Queued","CompanySetupPending",null,"",DateTimeOffset.UtcNow));
        if(registerCompany.IsEnabled||updateCompany.IsEnabled||saveSettings.IsEnabled)throw new InvalidOperationException("Queued company mutation allowed another mutation or settings change.");
        ShowCompanyOperation(new(Guid.NewGuid(),DeliveryEnvironment.Test,"RegisterCompany","OutcomeUnknown","CompanyOutcomeUnknown",null,"",DateTimeOffset.UtcNow));
        if(registerCompany.IsEnabled||updateCompany.IsEnabled||!checkCompany.IsEnabled)throw new InvalidOperationException("Uncertain company outcome must require a fresh check.");
        ((TextBox)fields["Company.Name"]).Text="Edited";
        if(checkCompany.IsEnabled||configureWebhooks.IsEnabled||checkWebhooks.IsEnabled)throw new InvalidOperationException("Unsaved settings enabled a provider action.");
    }
    private async Task Health(){var health=await api!.Get<HealthView>("admin/health");var jobs=await api.Get<List<JobView>>("admin/jobs");new JobsWindow(api,health,jobs){Owner=Owner}.ShowDialog();result.Text=L.Text("Connected");}
}
public sealed class SettingsWindow:DialogWindow
{
    public SettingsWindow(ApiClient? api,Dictionary<string,string> values){Title=L.Text("Settings");Width=1000;Height=820;MinWidth=820;MinHeight=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;Content=new SettingsPage(api,values){Margin=new Thickness(24)};}
}
public sealed class Prompt:DialogWindow
{
    public Prompt(string message,bool confirm)
    {
        Title="Peppol Workspace";Width=590;Height=330;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;var panel=new DockPanel{Margin=new Thickness(28)};var buttons=new WrapPanel{Margin=new Thickness(0,20,0,0)};DockPanel.SetDock(buttons,Dock.Bottom);buttons.Children.Add(Ui.Button("Confirm",()=>DialogResult=true,true,"Check"));if(confirm)buttons.Children.Add(Ui.Button("Cancel",()=>DialogResult=false));panel.Children.Add(buttons);panel.Children.Add(new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,FontSize=15});Content=panel;
    }
    public static bool Confirm(Window owner,string message)=>new Prompt(message,true){Owner=owner}.ShowDialog()==true;
    public static void Show(Window owner,string message)=>new Prompt(message,false){Owner=owner}.ShowDialog();
}
