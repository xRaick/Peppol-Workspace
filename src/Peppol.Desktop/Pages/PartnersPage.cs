using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class PartnersPage:UserControl
{
    public TabControl Tabs {get;}=new();
    public DirectoryPage Directory {get;}=new();
    public bool DirectorySelected=>Tabs.SelectedIndex==1;
    public string? Identifier {get;private set;}
    public int Offset {get;private set;}
    public Action? Changed;public Action<Guid>? OpenRequested;
    public TextBox Search {get;}=new(){Margin=new Thickness(0,0,12,0)};
    public ComboBox Role {get;}=new(){MinWidth=170,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,12,0)};
    public ComboBox State {get;}=new(){MinWidth=190,VerticalAlignment=VerticalAlignment.Bottom};
    public DataGrid List {get;}=new();private readonly DockPanel overview=new();private readonly DockPanel detail=new();private readonly Grid body=new();
    private readonly TextBlock totals=new(){VerticalAlignment=VerticalAlignment.Center,Foreground=Ui.Brush("Muted")};private readonly TextBlock empty=new(){Text=L.Text("PartnersEmpty"),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(40),Foreground=Ui.Brush("Muted")};
    private readonly Button previous;private readonly Button next;private readonly Button open;private readonly TextBlock name=new(){FontWeight=FontWeights.SemiBold,FontSize=19,TextWrapping=TextWrapping.Wrap};private readonly CheckBox peppolOnly=new(){Style=(Style)Application.Current.FindResource("Switch"),Content=L.Text("PeppolOnly")};private readonly TextBlock notice=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,5,0,10)};private ApiClient? api;private DeliveryEnvironment environment;
    private readonly TextBox invoiceEmail=new(){MinWidth=215,MaxWidth=380,HorizontalAlignment=HorizontalAlignment.Left,IsReadOnly=true,MaxLength=254};
    private readonly Button savePolicy;
    private readonly Button saveEmail;
    private readonly TextBlock saveStatus=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted")};
    private bool loaded;
    private bool canEditPolicy;
    private bool policyDirty;
    private bool emailDirty;
    private bool saving;
    private readonly Dictionary<string,DocumentsPage> details=[];public DocumentsPage Documents=>details[Identifier!];
    public PartnersPage()
    {
        Content=Tabs;Tabs.Items.Add(new TabItem{Header=L.Text("ArchivedPartners"),Content=body});Tabs.Items.Add(new TabItem{Header=L.Text("DirectoryTitle"),Content=Directory});Tabs.SelectedIndex=0;Tabs.SelectionChanged+=(_,e)=>{if(e.Source==Tabs)Changed?.Invoke();};body.Children.Add(overview);body.Children.Add(detail);detail.Visibility=Visibility.Collapsed;
        Search.ToolTip=L.Text("PartnerSearch");Search.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("PartnerSearch"));
        var filters=new DockPanel{Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(filters,Dock.Top);DockPanel.SetDock(State,Dock.Right);DockPanel.SetDock(Role,Dock.Right);filters.Children.Add(State);filters.Children.Add(Role);var searchHost=new StackPanel();searchHost.Children.Add(new TextBlock{Text=L.Text("PartnerSearch"),FontSize=11,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,5)});searchHost.Children.Add(Search);filters.Children.Add(searchHost);overview.Children.Add(filters);
        Role.ItemsSource=new[]{new FilterItem("",L.Text("AllPartners")),new FilterItem("Customer",L.Text("Customer")),new FilterItem("Supplier",L.Text("Supplier")),new FilterItem("Both",L.Text("BothRoles"))};Role.SelectedIndex=0;State.ItemsSource=new[]{new FilterItem("",L.Text("AllStatuses"))}.Concat(Enum.GetValues<DocumentState>().Select(s=>new FilterItem(s.ToString(),L.State(s))));State.SelectedIndex=0;
        var footer=new DockPanel{Margin=new Thickness(0,15,0,0)};DockPanel.SetDock(footer,Dock.Bottom);open=Ui.Button("PartnerOpen",()=>{if(List.SelectedItem is PartnerRow row)Select(row.Value.Identifier);},false,"Document");open.IsEnabled=false;DockPanel.SetDock(open,Dock.Right);footer.Children.Add(open);next=Ui.Button("Next",()=>{Offset+=100;Changed?.Invoke();},false,"Right");DockPanel.SetDock(next,Dock.Right);footer.Children.Add(next);previous=Ui.Button("Previous",()=>{Offset=Math.Max(0,Offset-100);Changed?.Invoke();},false,"Left");DockPanel.SetDock(previous,Dock.Right);footer.Children.Add(previous);footer.Children.Add(totals);overview.Children.Add(footer);
        void Column(string title,string property,double width)=>List.Columns.Add(new DataGridTextColumn{Header=L.Text(title),Binding=new Binding(property),Width=width});
        List.Columns.Add(new DataGridTextColumn{Header=L.Text("Party"),Binding=new Binding("Name"),Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=170});Column("Identifier","Identifier",175);Column("PartnerRole","Role",150);Column("Outgoing","Outgoing",90);Column("Incoming","Incoming",90);Column("PendingCount","Pending",95);Column("NeedsAttention","Attention",85);Column("LastActivity","LastActivity",150);
        var host=new Grid();host.Children.Add(List);host.Children.Add(empty);overview.Children.Add(new Border{Child=host,Padding=new Thickness(5),Background=Ui.Color("#FFFFFF"),CornerRadius=new CornerRadius(12)});
        Search.TextChanged+=(_,_)=>Filter();Role.SelectionChanged+=(_,_)=>Filter();State.SelectionChanged+=(_,_)=>Filter();List.SelectionChanged+=(_,_)=>open.IsEnabled=List.SelectedItem!=null;List.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject node&&ItemsControl.ContainerFromElement(List,node) is DataGridRow row&&row.Item is PartnerRow partner)Select(partner.Identifier);};List.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&List.SelectedItem is PartnerRow partner){Select(partner.Identifier);e.Handled=true;}};
        var header=new StackPanel{Margin=new Thickness(0,0,0,16)};var back=Ui.Button("BackPartners",Back,false,"Left");back.HorizontalAlignment=HorizontalAlignment.Left;header.Children.Add(back);header.Children.Add(name);header.Children.Add(new TextBlock{Text=L.Text("OriginalPartnerHint"),Foreground=Ui.Brush("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,12)});
        var controls=new WrapPanel();controls.Children.Add(peppolOnly);
        savePolicy=Ui.Button("SavePartnerSettings",async()=>await SaveSettings(false),false,"Save");
        controls.Children.Add(savePolicy);header.Children.Add(controls);
        var contact=new WrapPanel{Margin=new Thickness(0,5,0,3)};
        var contactField=new StackPanel{Margin=new Thickness(0,0,8,0)};
        Ui.Label(contactField,"PartnerInvoiceEmail");contactField.Children.Add(invoiceEmail);contact.Children.Add(contactField);
        System.Windows.Automation.AutomationProperties.SetName(invoiceEmail,L.Text("PartnerInvoiceEmail"));
        saveEmail=Ui.Button("SavePartnerInvoiceEmail",async()=>await SaveSettings(true),false,"Save");
        saveEmail.VerticalAlignment=VerticalAlignment.Bottom;contact.Children.Add(saveEmail);
        header.Children.Add(contact);
        peppolOnly.Checked+=(_,_)=>policyDirty=true;peppolOnly.Unchecked+=(_,_)=>policyDirty=true;
        invoiceEmail.TextChanged+=(_,_)=>emailDirty=true;
        header.Children.Add(saveStatus);
        header.Children.Add(notice);DockPanel.SetDock(header,Dock.Top);detail.Children.Add(header);
    }
    private void Filter(){Offset=0;Changed?.Invoke();}
    public string Query()=>$"partners?search={Uri.EscapeDataString(Search.Text)}&role={(Role.SelectedItem as FilterItem)?.Key}&status={(State.SelectedItem as FilterItem)?.Key}&skip={Offset}";
    public void Show(PartnerPage page){if(page.Items.Count==0&&page.Skip>0){Offset=page.TotalCount==0?0:((page.TotalCount-1)/page.Take)*page.Take;Changed?.Invoke();return;}var selected=(List.SelectedItem as PartnerRow)?.Identifier;var rows=page.Items.Select(x=>new PartnerRow(x)).ToArray();List.ItemsSource=rows;List.SelectedItem=rows.FirstOrDefault(x=>x.Identifier==selected);previous.IsEnabled=page.Skip>0;next.IsEnabled=page.HasMore;totals.Text=string.Format(L.Text("PartnerResultsCount"),page.TotalCount==0?0:page.Skip+1,page.Skip+page.Items.Count,page.TotalCount);empty.Visibility=page.Items.Count==0?Visibility.Visible:Visibility.Collapsed;}
    public void Select(string identifier)
    {
        Identifier=identifier;loaded=false;canEditPolicy=false;invoiceEmail.Text="";policyDirty=false;emailDirty=false;saveStatus.Text="";SetSettingsControls();if(!details.TryGetValue(identifier,out var documents)){documents=new DocumentsPage("Partner"){PartnerIdentifier=identifier};documents.FiltersChanged=()=>Changed?.Invoke();documents.PreviousRequested=()=>{documents.Offset=Math.Max(0,documents.Offset-100);Changed?.Invoke();};documents.NextRequested=()=>{documents.Offset+=100;Changed?.Invoke();};documents.OpenRequested=row=>OpenRequested?.Invoke(row.Id);if(State.SelectedIndex>0)documents.StatusFilter.SelectedIndex=State.SelectedIndex;details[identifier]=documents;}
        if(detail.Children.Count>1)detail.Children.RemoveAt(1);detail.Children.Add(documents);overview.Visibility=Visibility.Collapsed;detail.Visibility=Visibility.Visible;name.Text=identifier;notice.Text=L.Text("Working");Changed?.Invoke();
    }
    public void ShowDetail(PartnerView partner,DocumentPage documents,bool admin,ApiClient? client,DeliveryEnvironment env=DeliveryEnvironment.Test)
    {
        api=client;environment=env;loaded=true;canEditPolicy=admin;name.Text=partner.Name+" · "+partner.Identifier;
        if(!policyDirty||!admin){peppolOnly.IsChecked=partner.PeppolOnly;policyDirty=false;}
        if(!emailDirty){invoiceEmail.Text=partner.InvoiceEmail;emailDirty=false;}
        SetSettingsControls();notice.Text=L.Text(partner.PeppolOnly?"PeppolOnlyHint":"FallbackHint");Documents.Show(documents);
    }
    private void SetSettingsControls()
    {
        peppolOnly.IsEnabled=loaded&&canEditPolicy&&!saving;
        savePolicy.Visibility=canEditPolicy?Visibility.Visible:Visibility.Collapsed;
        savePolicy.IsEnabled=peppolOnly.IsEnabled;
        invoiceEmail.IsReadOnly=!loaded||saving;
        saveEmail.IsEnabled=loaded&&!saving;
    }
    private async Task SaveSettings(bool contact)
    {
        if(saving||!loaded||(!contact&&!canEditPolicy)||api is not {} client||Identifier is not {} identifier)return;
        var originalEnvironment=environment;
        var query="?identifier="+Uri.EscapeDataString(identifier);
        saving=true;SetSettingsControls();
        try
        {
            if(contact)
                await client.Put<Peppol.Contracts.ActionResult>("partners/invoice-email"+query,new PartnerInvoiceEmailUpdate(invoiceEmail.Text,originalEnvironment));
            else
                await client.Put<Peppol.Contracts.ActionResult>("admin/partners/policy"+query,new PartnerPolicyUpdate(peppolOnly.IsChecked==true,originalEnvironment));
            if(Identifier==identifier&&environment==originalEnvironment&&api==client)
            {
                if(contact)emailDirty=false;else policyDirty=false;
                saveStatus.Text=L.Text("Saved");Changed?.Invoke();
            }
        }
        catch(Exception ex){if(Identifier==identifier&&environment==originalEnvironment&&api==client)saveStatus.Text=ex.Message;}
        finally{saving=false;SetSettingsControls();}
    }
    public void Back(){Identifier=null;overview.Visibility=Visibility.Visible;detail.Visibility=Visibility.Collapsed;Changed?.Invoke();}
    public void ResetEnvironment(){Identifier=null;details.Clear();loaded=false;policyDirty=false;emailDirty=false;api=null;overview.Visibility=Visibility.Visible;detail.Visibility=Visibility.Collapsed;List.ItemsSource=null;Offset=0;}
}
public sealed class PartnerRow(PartnerView value)
{
    public PartnerView Value=>value;public string Name=>value.Name;public string Identifier=>value.Identifier;public int Outgoing=>value.Outgoing;public int Incoming=>value.Incoming;public int Pending=>value.Pending;public int Attention=>value.Attention;public string LastActivity=>value.LastActivityUtc.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language));public string Role=>L.Text(value.Outgoing>0&&value.Incoming>0?"BothRoles":value.Outgoing>0?"Customer":"Supplier");
}
