using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
namespace Peppol.Desktop;

public static class Theme
{
    public static bool IsDark {get;private set;}
    public sealed class Entry(string key):INotifyPropertyChanged
    {
        public Color Color=>Resolve(key,IsDark);
        public event PropertyChangedEventHandler? PropertyChanged;
        public void Changed()=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Color)));
    }
    private static readonly Dictionary<string,(Entry Entry,SolidColorBrush Brush)> Cache=new(StringComparer.OrdinalIgnoreCase);
    public static Brush Brush(string key)
    {
        if(Cache.TryGetValue(key,out var cached))return cached.Brush;
        var entry=new Entry(key);var brush=new SolidColorBrush(entry.Color);
        // A bound brush cannot be frozen by a sealed style; open controls update in place.
        BindingOperations.SetBinding(brush,SolidColorBrush.ColorProperty,new Binding(nameof(Entry.Color)){Source=entry,Mode=BindingMode.OneWay});brush.SetCurrentValue(SolidColorBrush.ColorProperty,entry.Color);Cache[key]=(entry,brush);return brush;
    }
    public static void Apply(bool dark){if(IsDark==dark)return;IsDark=dark;foreach(var value in Cache.Values.ToArray()){value.Entry.Changed();value.Brush.SetCurrentValue(SolidColorBrush.ColorProperty,value.Entry.Color);}}
    public static Color Resolve(string key,bool dark)
    {
        if(key=="PrimaryFill")return (Color)ColorConverter.ConvertFromString(dark?"#345FC8":"#285CE4");
        if(key=="CloseFill")return (Color)ColorConverter.ConvertFromString("#C73545");
        var color=(Color)ColorConverter.ConvertFromString(key);var hex=$"#{color.R:X2}{color.G:X2}{color.B:X2}";
        return dark&&Dark.TryGetValue(hex,out var value)?(Color)ColorConverter.ConvertFromString(value):color;
    }
    private static readonly Dictionary<string,string> Dark=new(StringComparer.OrdinalIgnoreCase)
    {
        ["#19243A"]="#E8EEF7",["#596A82"]="#B5C2D5",["#52627A"]="#B5C2D5",["#475569"]="#C2CDDE",
        ["#285CE4"]="#A4BFFF",["#244FA8"]="#B3CBFF",["#4C78DC"]="#8EAEFA",["#102A77"]="#C4D5FF",
        ["#FFFFFF"]="#192333",["#F5F7FB"]="#101722",["#F7F9FD"]="#1E2B3E",["#F8FAFE"]="#26374E",
        ["#E1E7F0"]="#3B4B61",["#D9E0EC"]="#3B4B61",["#F0F3F8"]="#2C3A4D",["#F0F4FC"]="#24354D",
        ["#EEF1F6"]="#293547",["#EAF0FF"]="#263B5B",["#EBF1FF"]="#263B5B",["#EDF3FF"]="#233650",["#EEF3FF"]="#233650",["#F0F5FF"]="#1D304B",
        ["#E6F5ED"]="#173C32",["#F0F8F4"]="#17332C",["#176647"]="#91E4BF",["#238761"]="#6AD6A7",
        ["#FFF0D2"]="#46351E",["#FFF3D9"]="#46351E",["#FFF5EF"]="#402D23",["#805000"]="#FFD58E",["#A34B26"]="#FFC19F",["#C26926"]="#F5B174",
        ["#FDE8E9"]="#47232C",["#FDEBEC"]="#47232C",["#FFF1F2"]="#3C232C",["#A52537"]="#FFBAC4",["#C73545"]="#FFBAC4",["#C84555"]="#F08C9A",
        ["#9FAEC6"]="#AEBED5",["#A1ADBF"]="#586B84",["#A9B5C7"]="#6F829E",["#BAC5D6"]="#667B98",["#A5B9ED"]="#8FAEEB",["#B6CDFF"]="#8FAEEB",["#CBDAFF"]="#8FAEEB"
    };
}
[MarkupExtensionReturnType(typeof(Brush))]
public sealed class ThemeBrushExtension:MarkupExtension
{
    public string Color {get;set;}="#FFFFFF";
    public ThemeBrushExtension(){}
    public ThemeBrushExtension(string color)=>Color=color;
    public override object ProvideValue(IServiceProvider serviceProvider)=>Theme.Brush(Color);
}
