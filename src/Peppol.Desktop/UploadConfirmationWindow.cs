using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace Peppol.Desktop;

public sealed class UploadConfirmationWindow:DialogWindow
{
    internal Button ConfirmButton{get;}
    internal Button CancelButton{get;}
    public UploadConfirmationWindow(IReadOnlyList<string> files)
    {
        Title=L.Text("ConfirmUploadTitle");Width=760;Height=550;MinWidth=600;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var layout=new DockPanel{Margin=new Thickness(24)};
        var heading=new StackPanel{Margin=new Thickness(0,0,0,14)};heading.Children.Add(new TextBlock{Text=string.Format(L.Text("ConfirmUploadCount"),files.Count),FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=Ui.Brush("Ink")});heading.Children.Add(new TextBlock{Text=L.Text("ConfirmUploadHint"),TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,10,0,0)});DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        CancelButton=Ui.Button("Cancel",()=>DialogResult=false);CancelButton.IsCancel=true;
        ConfirmButton=Ui.Button("ConfirmUpload",()=>DialogResult=true,true,"Upload");buttons.Children.Add(CancelButton);buttons.Children.Add(ConfirmButton);DockPanel.SetDock(buttons,Dock.Bottom);layout.Children.Add(buttons);
        var list=new StackPanel();foreach(var file in files){var row=new StackPanel();row.Children.Add(new TextBlock{Text=Path.GetFileName(file),TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,Foreground=Ui.Brush("Ink")});row.Children.Add(new TextBlock{Text=file,TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,5,0,0)});list.Children.Add(new Border{Child=row,Padding=new Thickness(12),CornerRadius=new CornerRadius(8),Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,8)});}
        layout.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Content=layout;Loaded+=(_,_)=>CancelButton.Focus();
    }
}
