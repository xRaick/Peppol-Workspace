using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace Peppol.Desktop;

public sealed class ModernDatePicker:UserControl
{
    public static readonly DependencyProperty SelectedDateProperty=DependencyProperty.Register(nameof(SelectedDate),typeof(DateTime?),typeof(ModernDatePicker),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,Changed));
    public DateTime? SelectedDate{get=>(DateTime?)GetValue(SelectedDateProperty);set=>SetValue(SelectedDateProperty,value);}
    public bool HasError{get;private set;}
    public event EventHandler? DateChanged;
    private readonly TextBox input=new(){Margin=new Thickness(0),BorderThickness=new Thickness(0),Padding=new Thickness(10,9,10,9),MinWidth=105};
    private readonly Popup popup=new(){AllowsTransparency=true,StaysOpen=false,Placement=PlacementMode.Bottom};
    private readonly Grid days=new();private readonly TextBlock monthLabel=new(){Foreground=Ui.Brush("Ink"),FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
    private readonly Border frame;private DateTime month=DateTime.Today;private bool syncing;
    public ModernDatePicker()
    {
        var row=new DockPanel();var calendar=Ui.Button("SelectDate",()=>{month=SelectedDate??DateTime.Today;BuildCalendar();popup.IsOpen=true;},false,"Calendar");calendar.Content=new Icon{Kind="Calendar",Size=18};calendar.Padding=new Thickness(7);calendar.Margin=new Thickness(0);calendar.BorderThickness=new Thickness(0);calendar.ToolTip=L.Text("SelectDate");calendar.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("SelectDate"));DockPanel.SetDock(calendar,Dock.Right);row.Children.Add(calendar);row.Children.Add(input);
        var host=new Grid();host.Children.Add(row);var hint=new TextBlock{Text=Culture(L.Language).DateTimeFormat.ShortDatePattern,Foreground=Ui.Brush("Muted"),Margin=new Thickness(11,0,38,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};host.Children.Add(hint);input.TextChanged+=(_,_)=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        frame=new Border{Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Child=host};Content=frame;
        var panel=new StackPanel{Width=294};var header=new Grid();header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});header.ColumnDefinitions.Add(new ColumnDefinition());header.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var previous=Ui.Button("Previous",()=>{month=month.AddMonths(-1);BuildCalendar();},false,"Left");previous.Content=new Icon{Kind="Left",Size=16};previous.Padding=new Thickness(8);var next=Ui.Button("Next",()=>{month=month.AddMonths(1);BuildCalendar();},false,"Right");next.Content=new Icon{Kind="Right",Size=16};next.Padding=new Thickness(8);Grid.SetColumn(monthLabel,1);Grid.SetColumn(next,2);header.Children.Add(previous);header.Children.Add(monthLabel);header.Children.Add(next);panel.Children.Add(header);panel.Children.Add(days);
        var footer=new WrapPanel{Margin=new Thickness(0,10,0,0)};footer.Children.Add(Ui.Button("Today",()=>{SelectedDate=DateTime.Today;RefreshText();popup.IsOpen=false;}));footer.Children.Add(Ui.Button("Clear",Reset));panel.Children.Add(footer);
        popup.Child=new Border{Child=panel,Padding=new Thickness(14),Background=Ui.Color("#FFFFFF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Margin=new Thickness(0,5,0,0)};popup.PlacementTarget=this;
        popup.Child.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;input.Focus();e.Handled=true;}};
        input.SetValue(System.Windows.Automation.AutomationProperties.NameProperty,L.Text("SelectDate")+" "+Culture(L.Language).DateTimeFormat.ShortDatePattern);
        input.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Down&&(Keyboard.Modifiers&ModifierKeys.Alt)!=0){month=SelectedDate??DateTime.Today;BuildCalendar();popup.IsOpen=true;days.Children.OfType<Button>().FirstOrDefault()?.Focus();e.Handled=true;}};
        input.LostKeyboardFocus+=(_,_)=>Commit();input.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Commit();e.Handled=true;}if(e.Key==Key.Escape)popup.IsOpen=false;};input.TextChanged+=(_,_)=>{if(!syncing){HasError=!string.IsNullOrWhiteSpace(input.Text)&&!TryDate(input.Text,out _);frame.BorderBrush=HasError?new SolidColorBrush(Color.FromRgb(191,59,64)):Ui.Brush("Line");DateChanged?.Invoke(this,EventArgs.Empty);}};Loaded+=(_,_)=>RefreshText();
    }
    public static CultureInfo Culture(string language)=>CultureInfo.GetCultureInfo(language=="de"?"de-DE":language=="fr"?"fr-FR":"en-GB");
    public static bool TryDate(string text,string language,out DateTime result)=>DateTime.TryParseExact(text.Trim(),[Culture(language).DateTimeFormat.ShortDatePattern,"d.M.yyyy","d/M/yyyy","yyyy-MM-dd"],Culture(language),DateTimeStyles.None,out result);
    private static bool TryDate(string text,out DateTime result)=>TryDate(text,L.Language,out result);
    private void Commit(){if(string.IsNullOrWhiteSpace(input.Text)){SelectedDate=null;HasError=false;}else if(TryDate(input.Text,out var value)){SelectedDate=value.Date;HasError=false;}else HasError=true;frame.BorderBrush=HasError?new SolidColorBrush(Color.FromRgb(191,59,64)):Ui.Brush("Line");input.ToolTip=HasError?L.Text("InvalidDate"):Culture(L.Language).DateTimeFormat.ShortDatePattern;DateChanged?.Invoke(this,EventArgs.Empty);}
    private static void Changed(DependencyObject sender,DependencyPropertyChangedEventArgs e){var picker=(ModernDatePicker)sender;picker.RefreshText();picker.DateChanged?.Invoke(picker,EventArgs.Empty);}
    private void RefreshText(){syncing=true;input.Text=SelectedDate?.ToString("d",Culture(L.Language))??"";input.ToolTip=L.Text("SelectDate")+" · "+Culture(L.Language).DateTimeFormat.ShortDatePattern;syncing=false;HasError=false;if(frame!=null)frame.BorderBrush=Ui.Brush("Line");}
    private void BuildCalendar()
    {
        var culture=Culture(L.Language);month=new DateTime(month.Year,month.Month,1);monthLabel.Text=month.ToString("MMMM yyyy",culture);days.Children.Clear();days.RowDefinitions.Clear();days.ColumnDefinitions.Clear();for(var col=0;col<7;col++)days.ColumnDefinitions.Add(new ColumnDefinition());for(var row=0;row<7;row++)days.RowDefinitions.Add(new RowDefinition{Height=new GridLength(36)});
        var first=culture.DateTimeFormat.FirstDayOfWeek;
        for(var col=0;col<7;col++){var label=new TextBlock{Text=culture.DateTimeFormat.AbbreviatedDayNames[((int)first+col)%7],FontSize=11,Foreground=Ui.Brush("Muted"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(label,col);days.Children.Add(label);}
        var offset=((int)month.DayOfWeek-(int)first+7)%7;
        for(var day=1;day<=DateTime.DaysInMonth(month.Year,month.Month);day++)
        {
            var date=month.AddDays(day-1);var button=new Button{Content=day.ToString(culture),Margin=new Thickness(1),Padding=new Thickness(0),MinHeight=32,Height=32,ToolTip=date.ToString("D",culture)};if(SelectedDate?.Date==date.Date)button.Style=(Style)Application.Current.FindResource("Primary");else if(date.Date==DateTime.Today)button.BorderBrush=Ui.Brush("Accent");button.Click+=(_,_)=>{SelectedDate=date;RefreshText();popup.IsOpen=false;input.Focus();};var index=offset+day-1;Grid.SetRow(button,1+index/7);Grid.SetColumn(button,index%7);days.Children.Add(button);
        }
    }
    public void PreviewCalendar(){month=SelectedDate??DateTime.Today;BuildCalendar();popup.IsOpen=true;}
    public void Reset(){SelectedDate=null;RefreshText();popup.IsOpen=false;DateChanged?.Invoke(this,EventArgs.Empty);}
    internal FrameworkElement CalendarVisual(){month=SelectedDate??DateTime.Today;BuildCalendar();return (FrameworkElement)popup.Child;}
}
