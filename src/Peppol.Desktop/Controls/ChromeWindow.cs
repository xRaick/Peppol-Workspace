using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
namespace Peppol.Desktop;

public class ChromeWindow:Window
{
    public ChromeWindow()
    {
        Style=(Style)Application.Current.FindResource(typeof(Window));WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=44,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(10)});
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand,(_,_)=>Close()));
        CommandBindings.Add(new CommandBinding(SystemCommands.MinimizeWindowCommand,(_,_)=>SystemCommands.MinimizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.MaximizeWindowCommand,(_,_)=>SystemCommands.MaximizeWindow(this)));
        CommandBindings.Add(new CommandBinding(SystemCommands.RestoreWindowCommand,(_,_)=>SystemCommands.RestoreWindow(this)));
        SourceInitialized+=(_,_)=>HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(Hook);
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.System&&e.SystemKey==Key.Space){SystemCommands.ShowSystemMenu(this,PointToScreen(new Point(8,44)));e.Handled=true;}};
    }
    private IntPtr Hook(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(message==0x0084&&ResizeMode==ResizeMode.CanResize&&Template.FindName("PART_Maximize",this) is Button max)
        {
            var x=(short)(lParam.ToInt64()&0xffff);var y=(short)((lParam.ToInt64()>>16)&0xffff);var point=max.PointToScreen(new Point());var scale=System.Windows.Media.VisualTreeHelper.GetDpi(max);
            if(x>=point.X&&x<point.X+max.ActualWidth*scale.DpiScaleX&&y>=point.Y&&y<point.Y+max.ActualHeight*scale.DpiScaleY){handled=true;return new IntPtr(9);}
        }
        if(message==0x00A1&&wParam.ToInt32()==9){handled=true;return IntPtr.Zero;}
        if(message==0x00A2&&wParam.ToInt32()==9){if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);else SystemCommands.MaximizeWindow(this);handled=true;}
        return IntPtr.Zero;
    }
}
