using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class DashboardPage:UserControl
{
    public Action<string>? NavigateRequested;public Action<Guid>? OpenRequested;
    private readonly TextBlock[] numbers=[];
    private readonly DataGrid activity=new(){RowHeight=58};private readonly Border empty;
    public DashboardPage()
    {
        var layout=new DockPanel();Content=layout;
        var intro=new DockPanel{Margin=new Thickness(0,0,0,23)};DockPanel.SetDock(intro,Dock.Top);var import=Ui.Button("ImportShortcut",()=>NavigateRequested?.Invoke("Send"),true,"Upload");DockPanel.SetDock(import,Dock.Right);intro.Children.Add(import);var greeting=new StackPanel();greeting.Children.Add(new TextBlock{Text=L.Text("DashboardWelcome"),FontSize=20,FontWeight=FontWeights.SemiBold});greeting.Children.Add(new TextBlock{Text=L.Text("DashboardHint"),Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,6,12,0),TextWrapping=TextWrapping.Wrap});intro.Children.Add(greeting);layout.Children.Add(intro);
        var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,0,0,24)};DockPanel.SetDock(cards,Dock.Top);layout.Children.Add(cards);var counts=new List<TextBlock>();
        foreach(var item in new[]{("PendingOutgoing","Current","Clock","pending"),("RecentIncoming","Last30Days","Inbox","received"),("RecentDelivered","Last30Days","Check","delivered"),("NeedsAttention","Current","Warning","attention")})
        {
            var panel=new StackPanel();var heading=new DockPanel();var icon=new Icon{Kind=item.Item3,Size=20,Foreground=Ui.Brush("Accent"),Margin=new Thickness(0,0,8,0)};DockPanel.SetDock(icon,Dock.Right);heading.Children.Add(icon);heading.Children.Add(new TextBlock{Text=L.Text(item.Item1),Foreground=Ui.Brush("Muted"),FontSize=12,TextWrapping=TextWrapping.Wrap,MinHeight=34});panel.Children.Add(heading);var count=new TextBlock{Text="—",FontSize=32,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,7,0,5)};counts.Add(count);panel.Children.Add(count);panel.Children.Add(new TextBlock{Text=L.Text(item.Item2),FontSize=11,Foreground=Ui.Brush("Muted")});
            var destination=item.Item4;var card=Ui.Button(item.Item1,()=>NavigateRequested?.Invoke(destination));card.Content=panel;card.Padding=new Thickness(18);card.Margin=new Thickness(0,0,10,0);card.HorizontalContentAlignment=HorizontalAlignment.Stretch;cards.Children.Add(card);
        }
        numbers=counts.ToArray();var header=new DockPanel{Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(header,Dock.Top);var all=Ui.Button("AllDocuments",()=>NavigateRequested?.Invoke("Archive"),false,"Right");DockPanel.SetDock(all,Dock.Right);header.Children.Add(all);header.Children.Add(new TextBlock{Text=L.Text("RecentActivity"),FontWeight=FontWeights.SemiBold,FontSize=17,VerticalAlignment=VerticalAlignment.Center});layout.Children.Add(header);
        activity.Columns.Add(new DataGridTextColumn{Header=L.Text("Number"),Binding=new Binding("Number"),Width=170});activity.Columns.Add(new DataGridTextColumn{Header=L.Text("Party"),Binding=new Binding("Party"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});activity.Columns.Add(new DataGridTextColumn{Header=L.Text("Activity"),Binding=new Binding("Label"),Width=240});activity.Columns.Add(new DataGridTextColumn{Header=L.Text("Date"),Binding=new Binding("Date"){StringFormat="g",ConverterCulture=ModernDatePicker.Culture(L.Language)},Width=170});
        var grid=new Grid();grid.Children.Add(activity);var placeholder=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};placeholder.Children.Add(new Icon{Kind="Dashboard",Size=40,Foreground=Ui.Color("#9FAEC6"),HorizontalAlignment=HorizontalAlignment.Center});placeholder.Children.Add(new TextBlock{Text=L.Text("ActivityEmpty"),FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,15,0,8),TextAlignment=TextAlignment.Center});placeholder.Children.Add(new TextBlock{Text=L.Text("DashboardEmptyHint"),Foreground=Ui.Brush("Muted"),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,MaxWidth=430});empty=new Border{Background=Ui.Color("#FFFFFF"),Child=placeholder};grid.Children.Add(empty);layout.Children.Add(new Border{Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(4),Child=grid});
        activity.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject node&&ItemsControl.ContainerFromElement(activity,node) is DataGridRow row&&row.Item is ActivityRow item)OpenRequested?.Invoke(item.Id);};activity.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&activity.SelectedItem is ActivityRow item){OpenRequested?.Invoke(item.Id);e.Handled=true;}};
    }
    public void Show(DashboardView data){var values=new[]{data.PendingOutgoing,data.ReceivedLast30Days,data.DeliveredLast30Days,data.NeedsAttention};for(var i=0;i<values.Length;i++)numbers[i].Text=values[i].ToString("N0");activity.ItemsSource=data.Activity.Select(x=>new ActivityRow(x));empty.Visibility=data.Activity.Count==0?Visibility.Visible:Visibility.Collapsed;}
}
public sealed class ActivityRow(DashboardActivity data)
{
    public Guid Id=>data.DocumentId;public string Number=>data.Number;public string Party=>data.Party;public string Label=>L.Text("Event."+data.Action)=="Event."+data.Action?data.Action:L.Text("Event."+data.Action);public DateTimeOffset Date=>data.TimestampUtc.ToLocalTime();
}
