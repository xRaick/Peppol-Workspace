using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Peppol.Desktop;

public sealed class Icon:Control
{
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(string),typeof(Icon),new FrameworkPropertyMetadata("Document",FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SizeProperty=DependencyProperty.Register(nameof(Size),typeof(double),typeof(Icon),new FrameworkPropertyMetadata(20d,FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind{get=>(string)GetValue(KindProperty);set=>SetValue(KindProperty,value);}public double Size{get=>(double)GetValue(SizeProperty);set=>SetValue(SizeProperty,value);}
    private static readonly Dictionary<string,string> Paths=new()
    {
        ["Dashboard"]="M3,3 L10,3 10,10 3,10 Z M14,3 L21,3 21,8 14,8 Z M3,14 L10,14 10,21 3,21 Z M14,12 L21,12 21,21 14,21 Z",
        ["Document"]="M6,2 L15,2 20,7 20,22 4,22 4,2 6,2 M14,2 L14,8 20,8 M8,12 L16,12 M8,16 L16,16",
        ["Send"]="M3,11 L21,3 15,21 11,13 3,11 M11,13 L21,3",["Inbox"]="M4,4 L20,4 22,15 22,21 2,21 2,15 4,4 M2,15 L8,15 10,18 14,18 16,15 22,15 M12,6 L12,13 M9,10 L12,13 15,10",
        ["Archive"]="M3,3 L21,3 21,8 3,8 Z M5,8 L5,21 19,21 19,8 M9,12 L15,12",
        ["Settings"]="M9,3 L15,3 16,7 20,8 20,15 16,17 15,21 9,21 8,17 4,15 4,8 8,7 Z M8,12 A4,4 0 1 0 16,12 A4,4 0 1 0 8,12",
        ["Search"]="M10,3 A7,7 0 1 0 10,17 A7,7 0 1 0 10,3 M15,15 L22,22",["Calendar"]="M4,5 L20,5 20,21 4,21 Z M8,2 L8,8 M16,2 L16,8 M4,10 L20,10 M8,14 L10,14 M14,14 L16,14 M8,18 L10,18",
        ["Refresh"]="M20,8 A9,9 0 1 0 21,15 M20,3 L20,9 14,9",["Upload"]="M12,17 L12,3 M6,9 L12,3 18,9 M3,16 L3,22 21,22 21,16",
        ["Check"]="M4,12 L9,17 20,6",["Warning"]="M12,2 L23,21 1,21 Z M12,8 L12,14 M12,18 L12,18.5",["Clock"]="M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 M12,6 L12,12 16,15",
        ["Mail"]="M2,4 L22,4 22,20 2,20 Z M2,5 L12,13 22,5",["Download"]="M12,2 L12,16 M6,10 L12,16 18,10 M3,17 L3,22 21,22 21,17",
        ["User"]="M8,7 A4,4 0 1 0 16,7 A4,4 0 1 0 8,7 M3,22 L3,19 C3,12 21,12 21,19 L21,22",["SignOut"]="M10,3 L3,3 3,21 10,21 M9,12 L22,12 M17,7 L22,12 17,17",
        ["ChevronDown"]="M5,9 L12,16 19,9",["Left"]="M15,5 L8,12 15,19",["Right"]="M9,5 L16,12 9,19",["Close"]="M5,5 L19,19 M19,5 L5,19",
        ["Minimize"]="M4,12 L20,12",["Maximize"]="M4,4 L20,4 20,20 4,20 Z",["Restore"]="M8,4 L20,4 20,16 M4,8 L16,8 16,20 4,20 Z",
        ["Link"]="M9,8 L12,5 C18,-1 26,7 19,13 L16,16 M15,16 L12,19 C6,25 -2,17 5,11 L8,8 M8,16 L16,8",["Save"]="M3,3 L18,3 21,6 21,21 3,21 Z M7,3 L7,9 17,9 17,3 M7,21 L7,14 17,14 17,21",
        ["Filter"]="M2,4 L22,4 15,12 15,20 9,23 9,12 Z",["Shield"]="M12,2 L21,6 20,15 Q18,21 12,23 Q6,21 4,15 L3,6 Z M8,12 L11,15 17,9"
    };
    protected override Size MeasureOverride(Size constraint)=>new(Size,Size);
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);var geometry=Geometry.Parse(Paths.GetValueOrDefault(Kind,Paths["Document"]));var side=Math.Min(ActualWidth,ActualHeight);dc.PushTransform(new TranslateTransform((ActualWidth-side)/2,(ActualHeight-side)/2));dc.PushTransform(new ScaleTransform(side/24,side/24));dc.DrawGeometry(null,new Pen(Foreground??Brushes.Black,1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round},geometry);dc.Pop();dc.Pop();
    }
}
