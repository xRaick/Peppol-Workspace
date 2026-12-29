using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Peppol.Contracts;
namespace Peppol.Desktop;

public static class PreviewData
{
    public static DocumentView[] Documents(bool populated)
    {
        if(!populated)return [];var now=DateTimeOffset.UtcNow;
        return [new(Guid.Parse("11111111-1111-1111-1111-111111111111"),"TEST-2026-0142","Beispielkunde SARL",1250,"EUR","Outgoing","Invoice",DocumentState.Ready,DeliveryEnvironment.Test,now,false,"9938:LU00000101","9938:LU00000000","REF-42","PO-101"),new(Guid.NewGuid(),"TEST-2026-0141","Beispiellieferant SA",420,"EUR","Incoming","Invoice",DocumentState.Received,DeliveryEnvironment.Test,now.AddHours(-2),false,"9938:LU00000000","9938:LU00000101","","",DeliveryChannel:"Peppol"),new(Guid.NewGuid(),"TEST-2026-0140","Beispielkunde GmbH",2817.50m,"EUR","Outgoing","Invoice",DocumentState.Delivered,DeliveryEnvironment.Test,now.AddDays(-1),true,"9938:LU00000101","9930:DE000000000","VER-140","PO-140","BusinessAccepted","Peppol"),new(Guid.NewGuid(),"TEST-2026-0139","Beispielkunde SA",750,"EUR","Outgoing","CreditNote",DocumentState.Invalid,DeliveryEnvironment.Test,now.AddDays(-1),false,"9938:LU00000101","9938:LU00000000","","")];
    }
    public static DashboardView Dashboard(DocumentView[] documents)=>new(documents.Count(x=>x.State==DocumentState.Ready),documents.Count(x=>x.Direction=="Incoming"),documents.Count(x=>x.State==DocumentState.Delivered),documents.Count(x=>x.State==DocumentState.Invalid),DateTimeOffset.UtcNow.AddDays(-30),documents.Select(x=>new DashboardActivity(x.Id,x.Number,x.Party,x.State==DocumentState.Delivered?"Delivery confirmed":x.Direction=="Incoming"?"Document received":x.State==DocumentState.Invalid?"Validation blocked":"Imported",x.CreatedUtc)).ToArray());
    public static Dictionary<string,string> Settings()=>new(){{"Company.Name","DEMO"},{"Company.Street",""},{"Company.City",""},{"Company.PostalCode",""},{"Company.Identifier","9938:LU00000101"},{"Environment","Test"},{"Live.Enabled","false"},{"Server.LiveUnlocked","False"},{"Smtp.Port","587"},{"Notifications.Recipient","invoices@example.invalid"}};
}
public static class Capture
{
    public static async Task Save(Window window,string path,double scale=1)
    {
        await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);window.UpdateLayout();var bitmap=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth*scale),(int)Math.Ceiling(window.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);bitmap.Render(window);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);using var output=File.Create(path);png.Save(output);
    }
}
