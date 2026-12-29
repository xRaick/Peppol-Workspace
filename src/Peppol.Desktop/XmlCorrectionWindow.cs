using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Peppol.Contracts;

namespace Peppol.Desktop;

internal sealed class XmlCorrectionWindow : DialogWindow
{
    public XmlCorrectionWindow(string number,XmlCorrectionReview review,bool recommended=false)
    {
        Title=L.Text("ReviewXmlCorrections");
        Width=750; MinWidth=560; MaxHeight=SystemParameters.WorkArea.Height*0.9;
        SizeToContent=SizeToContent.Height; WindowStartupLocation=WindowStartupLocation.CenterOwner;

        var layout=new DockPanel{Margin=new Thickness(22)};
        var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
        var cancel=Ui.Button(recommended?"XmlRepairLater":"Cancel",()=>DialogResult=false);cancel.IsCancel=true;buttons.Children.Add(cancel);
        var approve=Ui.Button("XmlRepairApply",()=>DialogResult=true,true,"Check");
        approve.Content=new TextBlock{Text=string.Format(L.Text(review.Changes.Count==1?"XmlRepairApply":"XmlRepairApplyMany"),review.Changes.Count)};
        System.Windows.Automation.AutomationProperties.SetName(approve,((TextBlock)approve.Content).Text);
        buttons.Children.Add(approve);
        DockPanel.SetDock(buttons,Dock.Bottom);layout.Children.Add(buttons);

        var panel=new StackPanel();
        var headline=string.Format(L.Text(review.Changes.Count==1?"XmlRepairOne":"XmlRepairMany"),review.Changes.Count);
        panel.Children.Add(Text(headline,23,true));
        panel.Children.Add(Text(number,13,muted:true));
        if(recommended)panel.Children.Add(Text(L.Text("XmlRepairRecommendation"),13));
        var summary=new StackPanel{Margin=new Thickness(0,10,0,6)};
        foreach(var group in review.Changes.GroupBy(change=>change.Field))
        {
            var first=group.First(); var count=group.Count();
            var description=first.Field=="XmlRepairRegistration"
                ? (first.Before.Length==0?string.Format(L.Text("XmlRepairInsertNumber"),first.After):string.Format(L.Text("XmlRepairReplaceNumber"),first.Before,first.After))
                : L.Text(count==1?"XmlRepairCleanOne":"XmlRepairCleanMany");
            var row=new DockPanel{Margin=new Thickness(0,0,0,8)};
            var countLabel=new Border{Child=Text(count.ToString(),18,true),Background=Ui.Color("#EAF0FF"),CornerRadius=new CornerRadius(8),
                Padding=new Thickness(12,5,12,5),Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top};
            DockPanel.SetDock(countLabel,Dock.Left);row.Children.Add(countLabel);
            var copy=new StackPanel();copy.Children.Add(Text(L.Text(first.Field),15,true));copy.Children.Add(Text(description,13,muted:true));row.Children.Add(copy);
            summary.Children.Add(row);
        }
        panel.Children.Add(new Border{Child=summary,Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(12,4,12,4),Margin=new Thickness(0,12,0,10)});
        if(review.Notice.Length>0)panel.Children.Add(Text(L.Text(review.Notice),13,muted:true));

        var technical=new Expander{Header=L.Text("TechnicalDetails"),Margin=new Thickness(0,6,0,10)};
        technical.Expanded+=(_,_)=>technical.Content??=TechnicalDetails(review.Changes);
        panel.Children.Add(technical);
        panel.Children.Add(Text(L.Text("XmlRepairRecheck"),13,muted:true));
        layout.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Content=layout;
        Loaded+=(_,_)=>cancel.Focus();
    }

    private static FrameworkElement TechnicalDetails(IReadOnlyList<XmlCorrectionChange> changes)
    {
        var panel=new StackPanel{Margin=new Thickness(0,8,0,0)};
        var selector=new ComboBox{ItemsSource=changes.Select((change,i)=>$"{i+1}. {L.Text(change.Field)} · {change.Rule}").ToArray()};
        panel.Children.Add(selector);
        var grid=new Grid{Margin=new Thickness(0,8,0,0)};
        grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
        TextBox AddPreview(string key,int column)
        {
            var stack=new StackPanel{Margin=column==0?new Thickness(0,0,6,0):new Thickness(6,0,0,0)};
            stack.Children.Add(Text(L.Text(key),13,true));
            var xml=Ui.Text("",true);xml.FontFamily=new FontFamily("Consolas");xml.Height=85;
            stack.Children.Add(xml);Grid.SetColumn(stack,column);grid.Children.Add(stack);return xml;
        }
        var before=AddPreview("XmlRepairBefore",0);var after=AddPreview("XmlRepairAfter",1);
        panel.Children.Add(grid);
        selector.SelectionChanged+=(_,_)=>
        {
            if(selector.SelectedIndex<0)return;
            var item=changes[selector.SelectedIndex];before.Text=item.BeforeXml;after.Text=item.AfterXml;
        };
        selector.SelectedIndex=0;
        return panel;
    }

    private static TextBlock Text(string text,double size,bool bold=false,bool muted=false)=>new()
    {
        Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        Foreground=Ui.Brush(muted?"Muted":"Ink"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,2)
    };
}
