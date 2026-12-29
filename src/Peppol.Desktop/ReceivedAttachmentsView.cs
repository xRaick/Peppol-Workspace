using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class ReceivedAttachmentsView:UserControl
{
    private readonly ApiClient api;private readonly Guid id;
    internal DataGrid Files{get;}=new(){AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,MinHeight=130};
    internal Button DownloadButton{get;}
    private readonly Button refresh;private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,8,0,10)};
    private readonly StackPanel details=new(){Margin=new Thickness(0,12,0,0)};
    private EmbeddedDocumentsView? current;private bool loaded;private bool working;
    public ReceivedAttachmentsView(ApiClient client,Guid documentId)
    {
        api=client;id=documentId;var layout=new DockPanel{Margin=new Thickness(16)};var heading=new StackPanel();heading.Children.Add(Text(L.Text("EmbeddedDocuments"),21,true));heading.Children.Add(Text(L.Text("EmbeddedDocumentsHint"),13));heading.Children.Add(status);DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
        var footer=new StackPanel();var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};refresh=Ui.Button("Refresh",async()=>await Reload(),false,"Refresh");DownloadButton=Ui.Button("ExportFile",async()=>await Save(),true,"Download");DownloadButton.IsEnabled=false;buttons.Children.Add(refresh);buttons.Children.Add(DownloadButton);footer.Children.Add(new ScrollViewer{Content=details,MaxHeight=230,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});footer.Children.Add(buttons);DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        Files.Columns.Add(new DataGridTextColumn{Header=L.Text("FileName"),Binding=new Binding("Name"),Width=new DataGridLength(2,DataGridLengthUnitType.Star)});Files.Columns.Add(new DataGridTextColumn{Header=L.Text("EmbeddedMime"),Binding=new Binding("MimeCode"),Width=new DataGridLength(2,DataGridLengthUnitType.Star)});Files.Columns.Add(new DataGridTextColumn{Header=L.Text("EmbeddedSize"),Binding=new Binding("Length"){Converter=new EmbeddedSizeConverter()},Width=110});Files.Columns.Add(new DataGridTextColumn{Header=L.Text("Status"),Binding=new Binding("Error"){Converter=new EmbeddedErrorConverter()},Width=new DataGridLength(2,DataGridLengthUnitType.Star)});
        Files.SelectionChanged+=(_,_)=>Select();layout.Children.Add(Files);Content=layout;Loaded+=async(_,_)=>{if(!loaded){loaded=true;await Reload();}};
    }
    private static TextBlock Text(string value,int size=13,bool bold=false)=>new(){Text=value,TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Ink"),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,6)};
    private void Select()
    {
        details.Children.Clear();DownloadButton.IsEnabled=!working&&Files.SelectedItem is EmbeddedDocumentView{Downloadable:true};
        if(Files.SelectedItem is not EmbeddedDocumentView file)return;
        details.Children.Add(Text(file.Name,15,true));if(file.Description.Length>0)details.Children.Add(Text(file.Description));if(file.Error.Length>0)details.Children.Add(new TextBlock{Text=L.Text(file.Error),Foreground=Ui.Color("#A52537"),TextWrapping=TextWrapping.Wrap});
        details.Children.Add(new Expander{Header=L.Text("TechnicalDetails"),Content=Ui.Text(L.Text("EmbeddedOriginalName")+": "+file.OriginalName+"\n"+L.Text("EmbeddedReference")+": "+file.Reference+"\nSHA-256: "+file.Sha256+"\n"+L.Text("EmbeddedSourceHash")+": "+current?.SourceSha256,true)});
    }
    internal async Task Reload()
    {
        if(working)return;working=true;refresh.IsEnabled=false;DownloadButton.IsEnabled=false;status.Text=L.Text("Working");
        try{var result=await api.Get<EmbeddedDocumentsView>($"documents/{id}/embedded");current=result;Files.SelectedItem=null;Files.ItemsSource=result.Items;details.Children.Clear();status.Text=(result.Items.Count==0?L.Text("EmbeddedNone"):L.Text("EmbeddedCount")+" "+result.Items.Count)+(result.Warning.Length>0?"\n"+L.Text(result.Warning):"");}
        catch(Exception ex){current=null;Files.ItemsSource=null;details.Children.Clear();status.Text=L.Text("EmbeddedLoadFailed")+"\n"+ex.Message;}
        finally{working=false;refresh.IsEnabled=true;Select();}
    }
    internal string? SelectedRoute()=>current!=null&&Files.SelectedItem is EmbeddedDocumentView{Downloadable:true} file?$"documents/{id}/embedded/{file.Index}?sourceId={current.SourceId:D}&sourceSha256={Uri.EscapeDataString(current.SourceSha256)}":null;
    private async Task Save()
    {
        var route=SelectedRoute();if(route==null||Files.SelectedItem is not EmbeddedDocumentView file||working)return;working=true;refresh.IsEnabled=false;DownloadButton.IsEnabled=false;
        try{await Ui.SaveFile(Window.GetWindow(this),api,route,file.Name);}
        catch(Exception ex){status.Text=L.Text("EmbeddedLoadFailed")+"\n"+ex.Message;}
        finally{working=false;refresh.IsEnabled=true;Select();}
    }
    private sealed class EmbeddedSizeConverter:IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>value is long length&&length>0?(length>=1024?(length/1024d).ToString("N1",ModernDatePicker.Culture(L.Language))+" KB":length.ToString("N0",ModernDatePicker.Culture(L.Language))+" B"):"—";
        public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
    }
    private sealed class EmbeddedErrorConverter:IValueConverter
    {
        public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>L.Text(value is string text&&text.Length>0?text:"EmbeddedReady");
        public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
    }
}
