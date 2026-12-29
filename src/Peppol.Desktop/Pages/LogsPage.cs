using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class LogsPage:UserControl
{
    public Action? Changed;public Action<Guid>? OpenRequested;
    public Guid? DocumentId {get;set;}
    public int Offset {get;set;}
    public TextBox Search {get;}=new(){Margin=new Thickness(0,0,10,0),MinWidth=180};
    public ComboBox Level {get;}=new(){MinWidth=145,Margin=new Thickness(0,0,10,0)};
    public ComboBox State {get;}=new(){MinWidth=145};
    public ModernDatePicker From {get;}=new(){SelectedDate=DateTime.Today.AddDays(-7)};
    public ModernDatePicker Until {get;}=new(){SelectedDate=DateTime.Today};
    public TabControl Tabs {get;}=new();public DataGrid Entries {get;}=new();public DataGrid Jobs {get;}=new();
    private readonly TextBlock health=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Ink")};private readonly TextBlock summary=new(){Foreground=Ui.Brush("Muted"),VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBox details=Ui.Text("",true);private readonly Button previous;private readonly Button next;private readonly Button retry;private readonly Button open;private readonly Button export;private readonly TextBlock scoped=new(){Foreground=Ui.Brush("Accent"),TextWrapping=TextWrapping.Wrap};
    private ApiClient? api;
    public bool JobsSelected=>Tabs.SelectedIndex==1;
    public bool ValidDates=>!From.HasError&&!Until.HasError&&(Until.SelectedDate??DateTime.Today)>=(From.SelectedDate??DateTime.Today.AddDays(-7))&&((Until.SelectedDate??DateTime.Today).AddDays(1)-(From.SelectedDate??DateTime.Today.AddDays(-7))).TotalDays<=31;
    public LogsPage()
    {
        var layout=new DockPanel();Content=layout;var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
        top.Children.Add(new Border{Child=new ScrollViewer{Content=health,MaxHeight=140,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Background=Ui.Color("#EDF3FF"),CornerRadius=new CornerRadius(10),Padding=new Thickness(15),Margin=new Thickness(0,0,0,14)});
        var filters=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(State,Dock.Right);DockPanel.SetDock(Level,Dock.Right);filters.Children.Add(State);filters.Children.Add(Level);Search.ToolTip=L.Text("LogSearch");Search.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("LogSearch"));filters.Children.Add(Search);top.Children.Add(new TextBlock{Text=L.Text("LogSearch"),Foreground=Ui.Brush("Muted"),FontSize=11,Margin=new Thickness(0,0,0,5)});top.Children.Add(filters);
        Level.ItemsSource=new[]{new FilterItem("Problems",L.Text("LogProblems")),new FilterItem("",L.Text("LogAllLevels")),new FilterItem("Error",L.Text("Log.Error")),new FilterItem("Warning",L.Text("Log.Warning")),new FilterItem("Information",L.Text("Log.Information"))};Level.SelectedIndex=0;
        State.ItemsSource=new[]{new FilterItem("Active",L.Text("JobActive")),new FilterItem("",L.Text("AllStatuses")),new FilterItem("Ready",L.Text("Job.Ready")),new FilterItem("Running",L.Text("Job.Running")),new FilterItem("Retrying",L.Text("Job.Retrying")),new FilterItem("Failed",L.Text("Job.Failed")),new FilterItem("Done",L.Text("Job.Done"))};State.SelectedIndex=0;
        var dates=new WrapPanel{Margin=new Thickness(0,0,0,12)};void DateField(string key,FrameworkElement input){var panel=new StackPanel{Margin=new Thickness(0,0,14,0),MinWidth=150};panel.Children.Add(new TextBlock{Text=L.Text(key),FontSize=11,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,4)});panel.Children.Add(input);dates.Children.Add(panel);}DateField("FromDate",From);DateField("ToDate",Until);var reset=Ui.Button("ResetFilters",()=>{DocumentId=null;scoped.Text="";Search.Clear();Offset=0;From.Reset();Until.Reset();From.SelectedDate=DateTime.Today.AddDays(-7);Until.SelectedDate=DateTime.Today;Level.SelectedIndex=0;State.SelectedIndex=0;Changed?.Invoke();},false,"Close");reset.VerticalAlignment=VerticalAlignment.Bottom;dates.Children.Add(reset);export=Ui.Button("ExportLogs",async()=>{if(api==null)return;try{await Ui.SaveFile(Window.GetWindow(this),api,"admin/logs/export"+LogQuery(false),"peppol-logs.json");}catch(Exception ex){details.Text=ex.Message;}},false,"Download");export.VerticalAlignment=VerticalAlignment.Bottom;dates.Children.Add(export);top.Children.Add(dates);top.Children.Add(scoped);
        var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);open=Ui.Button("OpenDocument",()=>{var id=JobsSelected?(Jobs.SelectedItem as ProcessingRow)?.Value.DocumentId:(Entries.SelectedItem as LogRow)?.Value.DocumentId;if(id!=null)OpenRequested?.Invoke(id.Value);},false,"Document");open.IsEnabled=false;DockPanel.SetDock(open,Dock.Right);footer.Children.Add(open);retry=Ui.Button("RetryProcessing",async()=>{if(api==null||Jobs.SelectedItem is not ProcessingRow row)return;retry!.IsEnabled=false;try{await api.Post<Peppol.Contracts.ActionResult>($"admin/jobs/{row.Value.Id}/retry",new{});details.Text=L.Text("Saved");Changed?.Invoke();}catch(Exception ex){details.Text=ex.Message;}},false,"Refresh");retry.IsEnabled=false;DockPanel.SetDock(retry,Dock.Right);footer.Children.Add(retry);next=Ui.Button("Next",()=>{Offset+=100;Changed?.Invoke();},false,"Right");DockPanel.SetDock(next,Dock.Right);footer.Children.Add(next);previous=Ui.Button("Previous",()=>{Offset=Math.Max(0,Offset-100);Changed?.Invoke();},false,"Left");DockPanel.SetDock(previous,Dock.Right);footer.Children.Add(previous);footer.Children.Add(summary);layout.Children.Add(footer);
        details.Height=125;details.Margin=new Thickness(0,12,0,0);details.ToolTip=L.Text("LogDetails");details.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("LogDetails"));DockPanel.SetDock(details,Dock.Bottom);layout.Children.Add(details);
        void Column(DataGrid grid,string key,string property,double width)=>grid.Columns.Add(new DataGridTextColumn{Header=L.Text(key),Binding=new Binding(property),Width=width});
        Column(Entries,"Date","Time",145);Column(Entries,"LogLevel","Level",90);Column(Entries,"LogComponent","Component",110);Column(Entries,"Number","Number",140);Entries.Columns.Add(new DataGridTextColumn{Header=L.Text("Activity"),Binding=new Binding("Message"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
        Column(Jobs,"Number","Number",150);Column(Jobs,"JobKind","Kind",120);Column(Jobs,"Status","State",120);Column(Jobs,"Failures","Failures",90);Column(Jobs,"NextAttempt","Due",155);Jobs.Columns.Add(new DataGridTextColumn{Header=L.Text("ErrorDetails"),Binding=new Binding("Error"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
        Tabs.Items.Add(new TabItem{Header=L.Text("LogEntries"),Content=Entries});Tabs.Items.Add(new TabItem{Header=L.Text("ProcessingJobs"),Content=Jobs});Tabs.SelectedIndex=1;layout.Children.Add(Tabs);ToggleFilters();
        Search.TextChanged+=(_,_)=>Filter();Level.SelectionChanged+=(_,_)=>Filter();State.SelectionChanged+=(_,_)=>Filter();From.DateChanged+=(_,_)=>Filter();Until.DateChanged+=(_,_)=>Filter();Tabs.SelectionChanged+=(_,e)=>{if(e.Source==Tabs){Offset=0;ToggleFilters();Select();Changed?.Invoke();}};Jobs.SelectionChanged+=(_,_)=>Select();Entries.SelectionChanged+=(_,_)=>Select();
    }
    private void ToggleFilters(){From.IsEnabled=Until.IsEnabled=Level.IsEnabled=export.IsEnabled=!JobsSelected;State.IsEnabled=JobsSelected;}
    private void Filter(){Offset=0;Changed?.Invoke();}
    public string LogQuery(bool page=true)=>$"?search={Uri.EscapeDataString(Search.Text)}&level={(Level.SelectedItem as FilterItem)?.Key}"+(DocumentId!=null?"&documentId="+DocumentId:"")+"&from="+Uri.EscapeDataString(new DateTimeOffset(From.SelectedDate??DateTime.Today.AddDays(-7)).ToUniversalTime().ToString("O"))+"&until="+Uri.EscapeDataString(new DateTimeOffset((Until.SelectedDate??DateTime.Today).AddDays(1)).ToUniversalTime().ToString("O"))+(page?"&skip="+Offset:"");
    public string JobQuery()=>$"?search={Uri.EscapeDataString(Search.Text)}&state={(State.SelectedItem as FilterItem)?.Key}&skip={Offset}"+(DocumentId!=null?"&documentId="+DocumentId:"");
    public void Show(OperationalLogPage page,ProcessingJobPage jobs,ApiClient? client)
    {
        api=client;var logId=(Entries.SelectedItem as LogRow)?.Value.Id;var jobId=(Jobs.SelectedItem as ProcessingRow)?.Value.Id;var logs=page.Items.Select(x=>new LogRow(x)).ToArray();var rows=jobs.Items.Select(x=>new ProcessingRow(x)).ToArray();Entries.ItemsSource=logs;Entries.SelectedItem=logs.FirstOrDefault(x=>x.Value.Id==logId);Jobs.ItemsSource=rows;Jobs.SelectedItem=rows.FirstOrDefault(x=>x.Value.Id==jobId);
        var total=JobsSelected?jobs.TotalCount:page.TotalCount;var skip=JobsSelected?jobs.Skip:page.Skip;var count=JobsSelected?jobs.Items.Count:page.Items.Count;if(count==0&&skip>0){Offset=total==0?0:((total-1)/100)*100;Changed?.Invoke();return;}summary.Text=total==0?L.Text(JobsSelected?"NoProcessingJobs":"NoLogEntries"):string.Format(L.Text("LogResults"),skip+1,skip+count,total);previous.IsEnabled=skip>0;next.IsEnabled=JobsSelected?jobs.HasMore:page.HasMore;
        var recent=page.LastHeartbeatUtc>DateTimeOffset.UtcNow.AddMinutes(-5);var worker=page.Worker;health.Text=L.Text(recent?"WorkerHeartbeatRecent":"WorkerHeartbeatMissing")+(page.LastHeartbeatUtc!=null?" · "+page.LastHeartbeatUtc.Value.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language)):"");
        if(worker!=null){health.Text+=$"\n{worker.Host} · v{worker.Version} · "+L.Text("WorkerPhase."+worker.Phase)+(worker.JobId!=null?" · "+L.Text("JobKind."+worker.JobKind)+" · "+worker.JobId:"");if(worker.ArchiveRoot.Length>0&&page.ServerArchiveRoot.Length>0&&!worker.ArchiveRoot.TrimEnd('\\','/').Equals(page.ServerArchiveRoot.TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase))health.Text+="\n"+L.Text("ArchiveMismatch")+"\nAPI: "+page.ServerArchiveRoot+"\nWorker: "+worker.ArchiveRoot;if(worker.Error.Length>0)health.Text+="\n"+worker.Error;if(!worker.JavaExists||!worker.JarExists)health.Text+="\n"+L.Text("ValidatorMissing")+$"\n{worker.JavaPath}\n{worker.JarPath}";}else health.Text+="\n"+L.Text("WorkerDiagnosticsUnavailable");if(!page.LogStorageAvailable)health.Text+="\n"+L.Text("LogStorageUnavailable");scoped.Text=DocumentId==null?"":L.Text("DocumentLogFilter")+" "+DocumentId;Select();
    }
    private void Select()
    {
        var job=JobsSelected?(Jobs.SelectedItem as ProcessingRow)?.Value:null;var log=!JobsSelected?(Entries.SelectedItem as LogRow)?.Value:null;open.IsEnabled=job?.DocumentId!=null||log?.DocumentId!=null;retry.IsEnabled=job?.State=="Failed"&&job.Kind is "Validate" or "Webhook";
        details.Text=job!=null?$"{L.Text("JobKind."+job.Kind)} · {job.Id}\n{L.Text("Job."+job.State)} · {L.Text("Failures")}: {job.Failures}\n{L.Text("NextAttempt")}: {job.AvailableUtc.ToLocalTime():O}\n{L.Text("StartedAt")}: {job.StartedUtc?.ToLocalTime():O}\n{job.Error}":log!=null?$"{log.TimestampUtc.ToLocalTime():O} · {log.Component}\n{L.Text(log.Level=="Warning"&&log.Message=="RuntimeError"?"RuntimeWarning":log.Message)}\n{log.Details}\n{L.Text("JobKind")}: {log.JobId}\n{L.Text("Number")}: {log.DocumentNumber} {log.DocumentId}":L.Text("SelectLogHint");
    }
}
public sealed class LogRow(OperationLog value)
{
    public OperationLog Value=>value;public string Time=>value.TimestampUtc.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language));public string Level=>L.Text("Log."+value.Level);public string Component=>value.Component;public string Number=>value.DocumentNumber;public string Message=>L.Text(value.Level=="Warning"&&value.Message=="RuntimeError"?"RuntimeWarning":value.Message);
}
public sealed class ProcessingRow(ProcessingJob value)
{
    public ProcessingJob Value=>value;public string Number=>value.DocumentNumber;public string Kind=>L.Text("JobKind."+value.Kind);public string State=>L.Text("Job."+(value.State=="Ready"&&value.Failures>0?"Retrying":value.State));public int Failures=>value.Failures;public string Due=>value.AvailableUtc.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language));public string Error=>value.Error;
}
