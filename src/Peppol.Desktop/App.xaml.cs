using System.Windows;
namespace Peppol.Desktop;
public partial class App:Application
{
    private bool unattended;
    public App(){DispatcherUnhandledException+=(_,e)=>{if(unattended){System.IO.File.WriteAllText(System.IO.Path.Combine(AppContext.BaseDirectory,"preview-error.txt"),e.Exception.ToString());Shutdown(1);}else Prompt.Show(MainWindow,e.Exception.Message);e.Handled=true;};}
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);unattended=e.Args.Length>0&&e.Args[0].StartsWith("--",StringComparison.Ordinal);using(var stream=GetResourceStream(new Uri("Assets/Peppol.xaml",UriKind.Relative)).Stream)Resources["AppMark"]=(System.Windows.Media.DrawingImage)System.Windows.Markup.XamlReader.Load(stream);var window=new MainWindow();MainWindow=window;
        if(e.Args.Length>=2&&e.Args[0]=="--verify-ui")
        {window.ShowActivated=false;window.ShowInTaskbar=false;window.Left=-10000;window.Show();await UiVerification.Run(window,System.IO.Path.GetFullPath(e.Args[1]));Shutdown();return;}
        if(e.Args.Length>=2&&e.Args[0]=="--preview")
        {
            window.ShowActivated=false;window.ShowInTaskbar=false;window.Left=-10000;window.Show();await window.CapturePreview(System.IO.Path.GetFullPath(e.Args[1]),e.Args.Length>2?e.Args[2]:"de",e.Args.Length>3?e.Args[3]:"Overview",e.Args.Length<=4||e.Args[4]!="empty",e.Args.Length>5?double.Parse(e.Args[5],System.Globalization.CultureInfo.InvariantCulture):1);Shutdown();return;
        }
        window.Show();
    }
}
