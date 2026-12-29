using System.IO;
using System.Windows;
using System.Windows.Controls;
using Peppol.Contracts;
using Peppol.Core;
namespace Peppol.Desktop;

public sealed class SendConfirmationWindow:DialogWindow
{
    public static ArtifactView Source(DocumentDetail detail)=>
        DocumentDownloads.Transmitted(detail)??
        (detail.Document.Environment==DeliveryEnvironment.Live?DocumentDownloads.Original(detail):null)??
        throw new InvalidDataException(L.Text("SendRecipientUnavailable"));

    public static InvoiceParty ReadRecipient(DocumentDetail detail,byte[] source)
    {
        var recipient=InvoiceReader.Read(source).Customer;
        var expected=detail.Document.Environment==DeliveryEnvironment.Test?detail.Document.Sender:detail.Document.Recipient;
        if(string.IsNullOrWhiteSpace(recipient.Identifier)||!string.Equals(recipient.Identifier,expected,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L.Text("SendRecipientUnavailable"));
        return recipient;
    }

    public SendConfirmationWindow(DocumentDetail detail,InvoiceParty recipient,IReadOnlyList<EmbeddedAttachment>? attachments=null)
    {
        Title=L.Text("SendReviewTitle");Width=700;Height=710;MinWidth=560;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var layout=new DockPanel{Margin=new Thickness(24)};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        buttons.Children.Add(Ui.Button("Cancel",()=>DialogResult=false));
        buttons.Children.Add(Ui.Button("Send",()=>DialogResult=true,true));
        DockPanel.SetDock(buttons,Dock.Bottom);layout.Children.Add(buttons);
        var body=new StackPanel();
        void Text(Panel panel,string text,int size=13,bool bold=false){panel.Children.Add(new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Ink"),Margin=new Thickness(0,0,0,8)});}
        void Party(string heading,InvoiceParty party,string background)
        {
            var content=new StackPanel();Text(content,L.Text(heading),15,true);Text(content,string.IsNullOrWhiteSpace(party.Name)?L.Text("RecipientNameUnavailable"):party.Name,19,true);
            Text(content,L.Text("Identifier")+": "+party.Identifier,15,true);
            if(!string.IsNullOrWhiteSpace(party.Address))Text(content,party.Address);
            if(!string.IsNullOrWhiteSpace(party.Vat))Text(content,L.Text("VatNumber")+": "+party.Vat);
            if(!string.IsNullOrWhiteSpace(party.Contact))Text(content,party.Contact);
            body.Children.Add(new Border{Background=Ui.Color(background),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(0,8,0,8),Child=content});
        }
        Text(body,L.Text("SendReviewTitle"),23,true);Text(body,detail.Document.Number,16,true);
        Text(body,L.Text(detail.Document.Environment==DeliveryEnvironment.Test?"SendTestRouting":"SendLiveRouting"));
        Party("ActualPeppolRecipient",recipient,"#F0F5FF");
        if(detail.Document.Environment==DeliveryEnvironment.Test)
            Party("OriginalInvoiceRecipient",detail.Invoice?.Customer??new(detail.Document.Party,detail.Document.Recipient,"","",""),"#FFFFFF");
        Text(body,L.Text("RecipientSourceNotice"));
        var files=new StackPanel();Text(files,L.Text("PeppolEmbeddedAttachments"),16,true);
        if(attachments==null||attachments.Count==0)Text(files,L.Text("PeppolNoEmbeddedAttachments"));
        else foreach(var file in attachments)Text(files,file.FileName+" · "+file.MimeCode+" · "+(file.Length/1024d).ToString("N1",ModernDatePicker.Culture(L.Language))+" KB");
        body.Children.Add(new Border{Background=Ui.Color("#F0F5FF"),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(0,8,0,8),Child=files});
        layout.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Content=layout;
    }
}
