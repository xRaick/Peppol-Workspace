using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Peppol.Contracts;
namespace Peppol.Desktop;

public record FilterItem(string Key,string Label){public override string ToString()=>Label;}
public sealed class DocumentRow(DocumentView document)
{
    public DocumentView Document=>document;public Guid Id=>document.Id;public string Number=>document.Number;public string Party=>document.Party;public decimal Amount=>document.Amount;public string Currency=>document.Currency;public string Channel=>document.DeliveryChannel.Length==0?"—":document.DeliveryChannel;public DateTimeOffset CreatedUtc=>document.CreatedUtc.ToLocalTime();
    public string StatusLabel=>DocumentPresentation.StatusLabel(document);public string StatusDetail=>document.LookupSimulated?L.Text("SimulationLookupLabel"):document.ProcessingStatus.Length>0?L.Text(document.ProcessingStatus):document.BusinessStatus.Length>0?L.Text(document.BusinessStatus):""; public string StatusTooltip=>StatusLabel+(StatusDetail.Length>0?" · "+StatusDetail:"");
    public Brush StatusBackground=>Ui.Color(DocumentPresentation.Palette(document).Background);
    public Brush StatusForeground=>Ui.Color(DocumentPresentation.Palette(document).Foreground);
}
public class DocumentsPage:UserControl
{
    public string PageKey{get;}
    public TextBox Search{get;}=new(){Margin=new Thickness(0),MinWidth=170};
    public ComboBox StatusFilter{get;}=new(){MinWidth=175};public ComboBox ChannelFilter{get;}=new(){MinWidth=140};public ComboBox DirectionFilter{get;}=new(){MinWidth=140};
    public ModernDatePicker FromDate{get;}=new();public ModernDatePicker ToDate{get;}=new();
    public DataGrid List{get;}=new();public TextBlock Results{get;}=new(){Foreground=Ui.Brush("Muted"),VerticalAlignment=VerticalAlignment.Center};
    public Button Previous{get;}public Button Next{get;}public Button Open{get;}public Border Empty{get;}
    public string PartnerIdentifier{get;set;}="";public string Category{get;set;}="";public int Offset{get;set;}
    public Action? FiltersChanged;public Action? PreviousRequested;public Action? NextRequested;public Action<DocumentRow>? OpenRequested;
    private readonly TextBlock emptyTitle=new(){FontSize=19,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,12,0,8)};
    private readonly TextBlock emptyHint=new(){Foreground=Ui.Brush("Muted"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=420};
    private readonly TextBlock searchPlaceholder=new(){Foreground=Ui.Brush("Muted"),Margin=new Thickness(38,0,0,0),IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,FontSize=12};
    private readonly TextBlock categoryLabel=new(){Foreground=Ui.Brush("Accent"),FontSize=12,Margin=new Thickness(0,0,0,10),Visibility=Visibility.Collapsed};
    private readonly DataGridTextColumn partyColumn;
    protected readonly DockPanel Layout=new();
    public DocumentsPage(string key)
    {
        PageKey=key;Content=Layout;
        var filters=new StackPanel{Margin=new Thickness(0,0,0,15)};filters.Children.Add(categoryLabel);DockPanel.SetDock(filters,Dock.Top);Layout.Children.Add(filters);if(key=="Send")filters.Visibility=Visibility.Collapsed;
        var first=new Grid();first.ColumnDefinitions.Add(new ColumnDefinition());first.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(215)});
        var search=new Grid{Margin=new Thickness(0,0,12,0)};Search.Padding=new Thickness(38,10,12,10);Search.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("FilterHint"));search.Children.Add(Search);search.Children.Add(new Icon{Kind="Search",Size=17,Foreground=Ui.Brush("Muted"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(12,0,0,0),IsHitTestVisible=false});search.Children.Add(searchPlaceholder);first.Children.Add(search);Grid.SetColumn(StatusFilter,1);first.Children.Add(StatusFilter);filters.Children.Add(first);
        var second=new WrapPanel{Margin=new Thickness(0,12,0,0)};AddFilter(second,"FromDate",FromDate);AddFilter(second,"ToDate",ToDate);AddFilter(second,"Channel",ChannelFilter);if(key is "Archive" or "Partner")AddFilter(second,"Direction",DirectionFilter);
        var reset=Ui.Button("ResetFilters",Reset,false,"Close");reset.VerticalAlignment=VerticalAlignment.Bottom;reset.Margin=new Thickness(0,0,0,0);second.Children.Add(reset);filters.Children.Add(second);
        var footer=new DockPanel{Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(footer,Dock.Bottom);Open=Ui.Button("OpenDocument",OpenSelected,false,"Document");Open.IsEnabled=false;DockPanel.SetDock(Open,Dock.Right);footer.Children.Add(Open);Next=Ui.Button("Next",()=>NextRequested?.Invoke(),false,"Right");DockPanel.SetDock(Next,Dock.Right);footer.Children.Add(Next);Previous=Ui.Button("Previous",()=>PreviousRequested?.Invoke(),false,"Left");DockPanel.SetDock(Previous,Dock.Right);footer.Children.Add(Previous);footer.Children.Add(Results);Layout.Children.Add(footer);
        List.Columns.Add(new DataGridTextColumn{Header=L.Text("Number"),Binding=new Binding("Number"),Width=155});partyColumn=new DataGridTextColumn{Header=L.Text(key=="Inbox"?"Supplier":key is "Send" or "Outbox"?"Customer":"Party"),Binding=new Binding("Party"),Width=new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=130};List.Columns.Add(partyColumn);List.Columns.Add(new DataGridTextColumn{Header=L.Text("Amount"),Binding=new Binding("Amount"){StringFormat="N2"},Width=110});List.Columns.Add(new DataGridTextColumn{Header=L.Text("Currency"),Binding=new Binding("Currency"),Width=90});
        var badge=new FrameworkElementFactory(typeof(Border));badge.SetBinding(ToolTipProperty,new Binding("StatusTooltip"));badge.SetBinding(Border.BackgroundProperty,new Binding("StatusBackground"));badge.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));badge.SetValue(Border.PaddingProperty,new Thickness(9,5,9,5));badge.SetValue(Border.HorizontalAlignmentProperty,HorizontalAlignment.Left);var label=new FrameworkElementFactory(typeof(TextBlock));label.SetBinding(TextBlock.TextProperty,new Binding("StatusLabel"));label.SetBinding(TextBlock.ForegroundProperty,new Binding("StatusForeground"));label.SetValue(TextBlock.FontSizeProperty,12d);label.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);label.SetBinding(ToolTipProperty,new Binding("StatusTooltip"));badge.AppendChild(label);var statusStack=new FrameworkElementFactory(typeof(StackPanel));statusStack.AppendChild(badge);var business=new FrameworkElementFactory(typeof(TextBlock));business.SetBinding(TextBlock.TextProperty,new Binding("StatusDetail"));business.SetBinding(TextBlock.ForegroundProperty,new Binding("StatusForeground"));business.SetValue(TextBlock.FontSizeProperty,10d);statusStack.AppendChild(business);List.Columns.Add(new DataGridTemplateColumn{Header=L.Text("Status"),CellTemplate=new DataTemplate{VisualTree=statusStack},Width=230});if(key=="Partner")List.Columns.Add(new DataGridTextColumn{Header=L.Text("Channel"),Binding=new Binding("Channel"),Width=100});List.Columns.Add(new DataGridTextColumn{Header=L.Text("Date"),Binding=new Binding("CreatedUtc"){StringFormat="g",ConverterCulture=ModernDatePicker.Culture(L.Language)},Width=155});
        var listHost=new Grid();listHost.Children.Add(List);var emptyContent=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};emptyContent.Children.Add(new Icon{Kind=key=="Inbox"?"Inbox":"Document",Size=42,Foreground=Ui.Color("#9FAEC6"),HorizontalAlignment=HorizontalAlignment.Center});emptyContent.Children.Add(emptyTitle);emptyContent.Children.Add(emptyHint);Empty=new Border{Background=Ui.Color("#FFFFFF"),Child=emptyContent,CornerRadius=new CornerRadius(12)};listHost.Children.Add(Empty);Layout.Children.Add(new Border{Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(4),Child=listHost});
        Search.TextChanged+=(_,_)=>{searchPlaceholder.Visibility=Search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Changed();};StatusFilter.SelectionChanged+=(_,_)=>Changed();ChannelFilter.SelectionChanged+=(_,_)=>Changed();DirectionFilter.SelectionChanged+=(_,_)=>Changed();FromDate.DateChanged+=(_,_)=>Changed();ToDate.DateChanged+=(_,_)=>Changed();
        List.SelectionChanged+=(_,_)=>Open.IsEnabled=List.SelectedItem is DocumentRow;List.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject node&&ItemsControl.ContainerFromElement(List,node) is DataGridRow)OpenSelected();};List.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){OpenSelected();e.Handled=true;}};
        Localize();Show(new DocumentPage([],0,0,100,false));
    }
    private static void AddFilter(Panel parent,string key,FrameworkElement field){var stack=new StackPanel{Margin=new Thickness(0,0,14,0),MinWidth=150};stack.Children.Add(new TextBlock{Text=L.Text(key),FontSize=11,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,5)});stack.Children.Add(field);parent.Children.Add(stack);}
    private void Changed(){Offset=0;FiltersChanged?.Invoke();}
    public void Localize()
    {
        searchPlaceholder.Text=L.Text("FilterHint");
        IEnumerable<FilterItem> statuses=PageKey=="Inbox"
            ?[new("InboxUnprocessed",L.Text("InboxUnprocessed")),new("InboxProcessed",L.Text("InboxProcessed"))]
            :Enum.GetValues<DocumentState>().Where(x=>x!=DocumentState.Deleted).Select(x=>new FilterItem(x.ToString(),L.State(x)));
        StatusFilter.ItemsSource=statuses.Prepend(new FilterItem("",L.Text("AllStatuses")));StatusFilter.SelectedIndex=0;
        ChannelFilter.ItemsSource=new[]{new FilterItem("",L.Text("AllChannels")),new FilterItem("Peppol","Peppol"),new FilterItem("Email",L.Text("Email"))};ChannelFilter.SelectedIndex=0;DirectionFilter.ItemsSource=new[]{new FilterItem("",L.Text("AllDirections")),new FilterItem("Outgoing",L.Text("Outgoing")),new FilterItem("Incoming",L.Text("Incoming"))};DirectionFilter.SelectedIndex=0;
    }
    public bool ValidDates=>!FromDate.HasError&&!ToDate.HasError&&(FromDate.SelectedDate==null||ToDate.SelectedDate==null||FromDate.SelectedDate<=ToDate.SelectedDate);
    public virtual string Query()
    {
        var direction=PageKey is "Send" or "Outbox"?"Outgoing":PageKey=="Inbox"?"Incoming":(DirectionFilter.SelectedItem as FilterItem)?.Key??"";
        var amount=decimal.TryParse(Search.Text,NumberStyles.Number,ModernDatePicker.Culture(L.Language),out var parsed)?"&amount="+parsed.ToString(CultureInfo.InvariantCulture):"";
        return $"documents/page?search={Uri.EscapeDataString(Search.Text)}&direction={direction}&status={(StatusFilter.SelectedItem as FilterItem)?.Key}&channel={(ChannelFilter.SelectedItem as FilterItem)?.Key}&category={Category}&partner={Uri.EscapeDataString(PartnerIdentifier)}&skip={Offset}{amount}"+(FromDate.SelectedDate is DateTime from?"&from="+Uri.EscapeDataString(new DateTimeOffset(from).ToUniversalTime().ToString("O")):"")+(ToDate.SelectedDate is DateTime to?"&until="+Uri.EscapeDataString(new DateTimeOffset(to.AddDays(1)).ToUniversalTime().ToString("O")):"");
    }
    public void Show(DocumentPage page)
    {
        categoryLabel.Visibility=Category.Length>0?Visibility.Visible:Visibility.Collapsed;categoryLabel.Text=L.Text("Filter."+Category);
        var selected=(List.SelectedItem as DocumentRow)?.Id;var rows=page.Items.Select(x=>new DocumentRow(x)).ToArray();List.ItemsSource=rows;List.SelectedItem=rows.FirstOrDefault(x=>x.Id==selected);Open.IsEnabled=List.SelectedItem!=null;Previous.IsEnabled=page.Skip>0;Next.IsEnabled=page.HasMore;Results.Text=string.Format(CultureInfo.CurrentCulture,L.Text("ResultsCount"),page.TotalCount==0?0:page.Skip+1,page.Skip+rows.Length,page.TotalCount);Empty.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
        var filtered=Search.Text.Length>0||FromDate.SelectedDate!=null||ToDate.SelectedDate!=null||StatusFilter.SelectedIndex>0||ChannelFilter.SelectedIndex>0||DirectionFilter.SelectedIndex>0||Category.Length>0;emptyTitle.Text=L.Text(filtered?"NoMatches":PageKey=="Inbox"?"InboxEmpty":"DocumentsEmpty");emptyHint.Text=L.Text(filtered?"NoMatchesHint":PageKey=="Inbox"?"InboxEmptyHint":PageKey=="Send"?"SendEmptyHint":"ArchiveEmptyHint");
    }
    public void Reset(){Category="";Search.Clear();StatusFilter.SelectedIndex=0;ChannelFilter.SelectedIndex=0;DirectionFilter.SelectedIndex=0;FromDate.Reset();ToDate.Reset();Offset=0;FiltersChanged?.Invoke();}
    private void OpenSelected(){if(List.SelectedItem is DocumentRow row)OpenRequested?.Invoke(row);}
}
public sealed class InboxPage():DocumentsPage("Inbox");
public sealed class ArchivePage():DocumentsPage("Archive");
public sealed class OutboxPage():DocumentsPage("Outbox");
public sealed class UploadRow(string name)
{
    public string Name{get;}=name;public string Message{get;set;}=L.Text("Waiting");public Guid? DocumentId{get;set;}
    internal bool AwaitingCorrectionReview{get;set;}
}
public sealed class SendPage:DocumentsPage
{
    public ObservableCollection<UploadRow> Uploads{get;}=[];public DataGrid UploadList{get;}=new(){AutoGenerateColumns=false,MaxHeight=125,RowHeight=35};public Action<string[]>? ImportRequested;public Button Choose{get;}
    private readonly TextBlock dropFeedback=new(){Foreground=Ui.Brush("Muted"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0),Visibility=Visibility.Collapsed};
    private readonly Border dropArea;
    internal Func<string[],bool>? ConfirmDrop{get;set;}
    private bool reviewingDrop;
    public override string Query()=>"documents/page?direction=Outgoing&ids="+string.Join(",",Uploads.Where(x=>x.DocumentId!=null).Select(x=>x.DocumentId!.Value).DefaultIfEmpty(Guid.Empty).Distinct());
    public SendPage():base("Send")
    {
        Previous.Visibility=Next.Visibility=Visibility.Collapsed;var panel=new StackPanel();var top=new DockPanel();Choose=Ui.Button("ChooseFiles",()=>{var open=new Microsoft.Win32.OpenFileDialog{Filter="UBL XML (*.xml)|*.xml",Multiselect=true};if(open.ShowDialog(Window.GetWindow(this))==true)ImportRequested?.Invoke(open.FileNames);},true,"Upload");DockPanel.SetDock(Choose,Dock.Right);top.Children.Add(Choose);var steps=new StackPanel();steps.Children.Add(new TextBlock{Text=L.Text("ImportSteps"),FontWeight=FontWeights.SemiBold,FontSize=15});steps.Children.Add(new TextBlock{Text=L.Text("DropHint"),Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,7,0,14),TextWrapping=TextWrapping.Wrap});steps.Children.Add(new TextBlock{Text=L.Text("FallbackHint"),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),MaxWidth=700,HorizontalAlignment=HorizontalAlignment.Left});top.Children.Add(steps);panel.Children.Add(top);var clear=Ui.Button("NewBatch",()=>{Uploads.Clear();UploadList.Visibility=Visibility.Collapsed;FiltersChanged?.Invoke();},false,"Document");clear.HorizontalAlignment=HorizontalAlignment.Left;clear.Margin=new Thickness(0,12,0,0);panel.Children.Add(clear);UploadList.ItemsSource=Uploads;UploadList.Columns.Add(new DataGridTextColumn{Header=L.Text("File"),Binding=new Binding("Name"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});UploadList.Columns.Add(new DataGridTextColumn{Header=L.Text("Status"),Binding=new Binding("Message"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});UploadList.Visibility=Visibility.Collapsed;panel.Children.Add(UploadList);
        Choose.VerticalAlignment=VerticalAlignment.Top;panel.Children.Add(dropFeedback);dropArea=new Border{Child=panel,Background=Ui.Color("#EDF3FF"),BorderBrush=Ui.Color("#CBDAFF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(20),Margin=new Thickness(0,0,0,20)};DockPanel.SetDock(dropArea,Dock.Top);Layout.Children.Insert(0,dropArea);
        AllowDrop=true;Background=Brushes.Transparent;
        AddHandler(DragDrop.PreviewDragEnterEvent,new DragEventHandler(DragOverFiles),true);
        AddHandler(DragDrop.PreviewDragOverEvent,new DragEventHandler(DragOverFiles),true);
        AddHandler(DragDrop.PreviewDragLeaveEvent,new DragEventHandler((_,e)=>{var point=e.GetPosition(this);if(point.X<0||point.Y<0||point.X>=ActualWidth||point.Y>=ActualHeight)HighlightDrop(false);}),true);
        AddHandler(DragDrop.PreviewDropEvent,new DragEventHandler((_,e)=>{e.Effects=DropFiles(e.Data)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}),true);
        Unloaded+=(_,_)=>HighlightDrop(false);
    }
    internal static string[] XmlDropFiles(IDataObject data)
    {
        try
        {
        if(!data.GetDataPresent(DataFormats.FileDrop)||data.GetData(DataFormats.FileDrop) is not string[] paths||paths.Length==0||paths.Length>25)return [];
        if(paths.Any(path=>!string.Equals(Path.GetExtension(path),".xml",StringComparison.OrdinalIgnoreCase)||!File.Exists(path)))return [];
        return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.ExternalException){return [];}
    }
    internal void HighlightDrop(bool active)
    {
        dropArea.BorderBrush=Ui.Brush(active?"Accent":"Line");dropArea.Background=Ui.Color(active?"#EAF0FF":"#EDF3FF");
        dropFeedback.Text=active?L.Text("DropRelease"):"";dropFeedback.Visibility=active?Visibility.Visible:Visibility.Collapsed;
    }
    private void DragOverFiles(object sender,DragEventArgs e)
    {
        var accepted=Choose.IsEnabled&&IsEnabled&&ImportRequested!=null&&(e.AllowedEffects&DragDropEffects.Copy)!=0&&XmlDropFiles(e.Data).Length>0;
        e.Effects=accepted?DragDropEffects.Copy:DragDropEffects.None;HighlightDrop(accepted);e.Handled=true;
    }
    internal bool DropFiles(IDataObject data)
    {
        HighlightDrop(false);
        if(reviewingDrop||!Choose.IsEnabled||!IsEnabled||ImportRequested==null){dropFeedback.Text=L.Text("DropBusy");dropFeedback.Visibility=Visibility.Visible;return false;}
        var files=XmlDropFiles(data);
        if(files.Length==0){dropFeedback.Text=L.Text("DropXmlOnly");dropFeedback.Visibility=Visibility.Visible;return false;}
        reviewingDrop=true;
        try
        {
            var confirmed=ConfirmDrop?.Invoke(files)??new UploadConfirmationWindow(files){Owner=Window.GetWindow(this)}.ShowDialog()==true;
            if(!confirmed)return false;
            if(!Choose.IsEnabled||!IsEnabled||ImportRequested==null)return false;
            ImportRequested(files);return true;
        }
        finally{reviewingDrop=false;}
    }
}
