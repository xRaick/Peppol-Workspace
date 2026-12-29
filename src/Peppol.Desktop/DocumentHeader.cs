using System.Windows;
using System.Windows.Controls;
using Peppol.Contracts;
namespace Peppol.Desktop;

public static class DocumentHeader
{
    public static FrameworkElement Create(DocumentDetail detail,FrameworkElement download,ContextMenu more,Action refresh)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var identity=new StackPanel{Margin=new Thickness(0,0,18,0)};identity.Children.Add(new TextBlock{Text=L.Text(detail.Document.Kind)+" · "+detail.Document.Number,ToolTip=detail.Document.Number,FontSize=20,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
        var state=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,10,0,0)};state.Children.Add(DocumentPresentation.Badge(detail.Document));state.Children.Add(new TextBlock{Text=L.Text(detail.Document.Environment==DeliveryEnvironment.Test?"Test":"Live"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0),Foreground=Ui.Brush("Muted")});identity.Children.Add(state);grid.Children.Add(identity);
        var commands=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};commands.Children.Add(download);
        Button? moreButton=null;moreButton=Ui.Button("MoreDocumentActions",()=>{more.PlacementTarget=moreButton;more.IsOpen=true;},false,"ChevronDown");moreButton.ContextMenu=more;commands.Children.Add(moreButton);
        var refreshButton=Ui.Button("Refresh",refresh,false,"Refresh");refreshButton.Content=new Icon{Kind="Refresh",Size=17};refreshButton.Width=42;refreshButton.Padding=new Thickness(9);refreshButton.ToolTip=L.Text("Refresh");commands.Children.Add(refreshButton);Grid.SetColumn(commands,1);grid.Children.Add(commands);
        return new Border{Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(18),Margin=new Thickness(0,0,0,12),Child=grid};
    }
}
