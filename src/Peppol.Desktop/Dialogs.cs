using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Peppol.Contracts;
namespace Peppol.Desktop;

public static class Ui
{
    public static Brush Brush(string key)=>(Brush)Application.Current.FindResource(key);
    public static Brush Color(string value)=>Theme.Brush(value);
    public static FrameworkElement ActionContent(string key,string? icon=null){var panel=new StackPanel{Orientation=Orientation.Horizontal};if(icon!=null)panel.Children.Add(new Icon{Kind=icon,Size=17,Margin=new Thickness(0,0,8,0)});panel.Children.Add(new TextBlock{Text=L.Text(key),VerticalAlignment=VerticalAlignment.Center});return panel;}
    public static Button Button(string key,Action action,bool primary=false,string? icon=null){icon??=key switch{"Send"=>"Send","Validate"=>"Check","CheckRecipient"=>"Search","Email"=>"Mail","AttachPdf"=>"Upload","ExportEvidence" or "ExportFile"=>"Download","Refresh"=>"Refresh","Save"=>"Save","Health"=>"Shield","ConfigureWebhooks"=>"Link","Confirm"=>"Check","Cancel"=>"Close","Retry" or "AllowResend"=>"Refresh",_=>null};var b=new Button{Content=ActionContent(key,icon),Style=(Style)Application.Current.FindResource(primary?"Primary":typeof(Button))};b.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text(key));b.Click+=(_,_)=>action();return b;}
    public static TextBox Text(string value,bool readOnly=false)=>new(){Text=value,IsReadOnly=readOnly,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    public static void Label(Panel panel,string key){panel.Children.Add(new TextBlock{Text=L.Text(key),Margin=new Thickness(0,6,0,0),TextWrapping=TextWrapping.Wrap});}
    public static async Task SaveFile(Window owner,ApiClient api,string route,string filename){var extension=Path.GetExtension(filename).ToLowerInvariant();var dialog=new SaveFileDialog{FileName=filename,DefaultExt=extension,AddExtension=true,Filter=extension==".xml"?"XML (*.xml)|*.xml|All files|*.*":extension==".pdf"?"PDF (*.pdf)|*.pdf|All files|*.*":"All files|*.*"};if(dialog.ShowDialog(owner)==true){var bytes=await api.Download(route);await File.WriteAllBytesAsync(dialog.FileName,bytes);}}
}
public class DialogWindow:ChromeWindow
{
    public DialogWindow(){Style=(Style)Application.Current.FindResource(typeof(Window));}
}
public sealed class ReasonWindow:DialogWindow
{
    private readonly TextBox reason=Ui.Text("");public string Reason=>reason.Text;
    public ReasonWindow(){Title=L.Text("AllowResend");Width=650;Height=330;WindowStartupLocation=WindowStartupLocation.CenterOwner;var panel=new StackPanel{Margin=new Thickness(24)};Ui.Label(panel,"ResendReason");reason.Height=120;panel.Children.Add(reason);panel.Children.Add(Ui.Button("Confirm",()=>{if(!string.IsNullOrWhiteSpace(reason.Text))DialogResult=true;}));Content=panel;}
}
public sealed record JobView(Guid Id,DeliveryEnvironment Environment,string Kind,string State,int Failures,string Error);
public sealed class JobsWindow:DialogWindow
{
    public JobsWindow(ApiClient api,HealthView health,List<JobView> jobs)
    {
        Title=L.Text("Health");Width=1020;Height=700;MinWidth=850;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterOwner;var panel=new DockPanel{Margin=new Thickness(24)};
        var summary=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,0,0,20)};
        void Metric(string key,string value){var stack=new StackPanel{Margin=new Thickness(15)};stack.Children.Add(new TextBlock{Text=L.Text(key),Foreground=Ui.Brush("Muted"),FontSize=12});stack.Children.Add(new TextBlock{Text=value,FontWeight=FontWeights.SemiBold,FontSize=18,Margin=new Thickness(0,8,0,0)});summary.Children.Add(new Border{Child=stack,Background=Ui.Color("#FFFFFF"),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,8,8)});}
        Metric("Database",L.Text(health.Database?"Available":"Unavailable"));Metric("ArchiveStorage",L.Text(health.Storage?"Available":"Unavailable"));Metric("Worker",L.Text(health.WorkerAlive?"Available":"Unavailable"));Metric("PendingJobs",health.PendingJobs.ToString());Metric("FailedJobs",health.FailedJobs.ToString());Metric("FreeStorage",$"{health.FreeBytes/1073741824d:N1} GB");DockPanel.SetDock(summary,Dock.Top);panel.Children.Add(summary);
        var details=new TextBlock{Text=L.Text("LastWebhook")+": "+(health.LastWebhookUtc?.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language))??"—")+" · "+L.Text("Validator")+": "+health.Validator,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,15),Foreground=Ui.Brush("Muted")};DockPanel.SetDock(details,Dock.Top);panel.Children.Add(details);
        var grid=new DataGrid{ItemsSource=jobs};foreach(var column in new[]{("Environment","Environment"),("JobKind","Kind"),("Status","State"),("Failures","Failures"),("ErrorDetails","Error")})grid.Columns.Add(new DataGridTextColumn{Header=L.Text(column.Item1),Binding=new System.Windows.Data.Binding(column.Item2),Width=new DataGridLength(column.Item2=="Error"?3:1,DataGridLengthUnitType.Star)});
        var retry=Ui.Button("Retry",async()=>{if(grid.SelectedItem is JobView job){try{await api.Post<Peppol.Contracts.ActionResult>($"admin/jobs/{job.Id}/retry",new{});Close();}catch(Exception ex){Prompt.Show(this,ex.Message);}}});retry.IsEnabled=false;grid.SelectionChanged+=(_,_)=>retry.IsEnabled=grid.SelectedItem is JobView selected&&selected.State=="Failed";DockPanel.SetDock(retry,Dock.Bottom);panel.Children.Add(retry);panel.Children.Add(grid);Content=panel;
    }
}
