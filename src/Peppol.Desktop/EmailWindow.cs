using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class EmailWindow:DialogWindow
{
    public EmailApproval? Approval{get;private set;}
    private EmailDraft current;
    private readonly Func<string[],Task<EmailDraft>>? upload;
    private readonly Func<Task<EmailDraft>>? reload;
    internal TextBox ToField{get;}=Ui.Text("");
    internal TextBox SubjectField{get;}=Ui.Text("");
    internal TextBox BodyField{get;}=Ui.Text("");
    internal Button ConfirmButton{get;}
    internal Button AttachButton{get;}
    internal Func<bool>? ConfirmWithoutPdf{get;set;}
    private readonly TextBlock pdfWarning=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Color("#805000"),Margin=new Thickness(0,0,0,10)};
    private readonly Button refreshButton;
    private readonly StackPanel attachments=new();
    private readonly TextBlock recipientHint=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,7,0,10)};
    private readonly TextBlock error=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Color("#A52537"),Margin=new Thickness(0,0,0,8)};
    private readonly ProgressBar progress=new(){Height=3,IsIndeterminate=true,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,8)};
    private bool working;private bool validReview=true;
    public EmailWindow(EmailDraft draft,Func<string[],Task<EmailDraft>>? attachPdf=null,Func<Task<EmailDraft>>? refresh=null)
    {
        current=draft;upload=attachPdf;reload=refresh;Title=L.Text("Email");Width=880;Height=Math.Min(900,SystemParameters.WorkArea.Height-60);MinWidth=650;MinHeight=580;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var layout=new DockPanel{Margin=new Thickness(24)};
        var footer=new StackPanel{Margin=new Thickness(0,14,0,0)};footer.Children.Add(pdfWarning);footer.Children.Add(error);footer.Children.Add(progress);var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Ui.Button("Cancel",()=>DialogResult=false);cancel.IsCancel=true;ConfirmButton=Ui.Button("ConfirmFallbackSend",Approve,true,"Send");buttons.Children.Add(cancel);buttons.Children.Add(ConfirmButton);footer.Children.Add(buttons);DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
        var panel=new StackPanel();panel.Children.Add(Text(L.Text("Email"),24,true));
        panel.Children.Add(Card(Text(L.Text(draft.LookupSimulated?"SimulationEmailNotice":"EmailNotice")),draft.LookupSimulated?"#FFF3D9":"#F0F5FF"));
        if(draft.Document is{} document)
        {
            var summary=new StackPanel();summary.Children.Add(Text(L.Text(document.Kind)+" · "+document.Number,18,true));Pair(summary,"Amount",document.Amount.ToString("N2",ModernDatePicker.Culture(L.Language))+" "+document.Currency);Pair(summary,"Customer",document.Customer);Pair(summary,"Identifier",document.Identifier);Pair(summary,"OriginalXmlEmail",document.OriginalEmail);panel.Children.Add(Card(summary));
        }
        var message=new StackPanel();Ui.Label(message,"To");ToField.Text=draft.To;ToField.AcceptsReturn=false;message.Children.Add(ToField);message.Children.Add(recipientHint);Ui.Label(message,"Subject");SubjectField.Text=draft.Subject;SubjectField.AcceptsReturn=false;message.Children.Add(SubjectField);Ui.Label(message,"Message");BodyField.Text=draft.Body;BodyField.MinHeight=150;BodyField.Height=190;BodyField.VerticalContentAlignment=VerticalAlignment.Top;message.Children.Add(BodyField);panel.Children.Add(Card(message));
        var files=new StackPanel();var heading=new DockPanel();AttachButton=Ui.Button("AddPdfFiles",async()=>{var picker=new OpenFileDialog{Filter="PDF (*.pdf)|*.pdf",Multiselect=true};if(picker.ShowDialog(this)==true)await UploadPdfs(picker.FileNames);},false,"Upload");refreshButton=Ui.Button("RefreshAttachments",async()=>await RefreshFiles(),false,"Refresh");DockPanel.SetDock(AttachButton,Dock.Right);DockPanel.SetDock(refreshButton,Dock.Right);heading.Children.Add(AttachButton);heading.Children.Add(refreshButton);heading.Children.Add(Text(L.Text("Attachments"),18,true));files.Children.Add(heading);files.Children.Add(Text(L.Text("ErpPdfMailHint"),12));files.Children.Add(attachments);files.Children.Add(Text(L.Text("PdfAttachPersistsHint"),12));panel.Children.Add(Card(files));
        layout.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});Content=layout;ShowFiles();Closed+=(_,_)=>validReview=false;
    }
    private static TextBlock Text(string text,int size=13,bool bold=false)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Ink"),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,8)};
    private static Border Card(FrameworkElement content,string color="#FFFFFF")=>new(){Child=content,Background=Ui.Color(color),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Margin=new Thickness(0,8,0,8)};
    private static void Pair(Panel panel,string key,string value){if(value.Length>0)panel.Children.Add(Text(L.Text(key)+": "+value));}
    private void ShowFiles()
    {
        pdfWarning.Text=L.Text("EmailMissingPdfWarning");pdfWarning.Visibility=HasPdf?Visibility.Collapsed:Visibility.Visible;
        ToField.IsReadOnly=current.Document?.Environment==DeliveryEnvironment.Test;
        var stored=current.Document?.StoredInvoiceEmail??"";
        recipientHint.Text=L.Text(ToField.IsReadOnly?"TestMailboxLocked":stored.Length>0?"PartnerInvoiceEmailReviewHint":current.Document?.OriginalEmail.Length>0?"XmlEmailReviewHint":"XmlEmailMissingHint");
        if(stored.Length>0)recipientHint.Text=string.Format(L.Text("PartnerInvoiceEmailResult"),stored)+"\n"+recipientHint.Text;
        attachments.Children.Clear();
        foreach(var file in current.Attachments)
        {
            var row=new StackPanel();var title=new StackPanel{Orientation=Orientation.Horizontal};title.Children.Add(new Icon{Kind="Document",Size=18,Margin=new Thickness(0,0,8,0)});title.Children.Add(Text(L.Text(file.Kind is "Original" or "Transmission" or "FallbackTransmission" or "CorrectedXml"?"MailXmlAttachment":file.Kind=="NavisionPdf"?"MailErpPdfAttachment":"MailRenderedPdfAttachment"),14,true));row.Children.Add(title);row.Children.Add(Text(file.Name));row.Children.Add(Text((file.Length/1024d).ToString("N1",ModernDatePicker.Culture(L.Language))+" KB",12));
            row.Children.Add(new Expander{Header=L.Text("TechnicalDetails"),Content=Ui.Text("SHA-256: "+file.Sha256+"\nID: "+file.Id,true)});attachments.Children.Add(Card(row,"#F0F5FF"));
        }
        UpdateButtons();
    }
    private bool HasPdf=>current.Attachments.Any(x=>x.Kind=="NavisionPdf");
    private void Approve()
    {
        if(working||!validReview)return;
        var withoutPdf=!HasPdf;
        if(withoutPdf&&!(ConfirmWithoutPdf?.Invoke()??Prompt.Confirm(this,L.Text("EmailWithoutPdfConfirm"))))return;
        Approval=new(ToField.Text.Trim(),SubjectField.Text,BodyField.Text,true,current.Attachments.Select(x=>x.Id).ToArray(),current.AttachmentFingerprint,withoutPdf,current.Document?.StoredInvoiceEmail);DialogResult=true;
    }
    private void UpdateButtons(){ConfirmButton.IsEnabled=validReview&&!working;AttachButton.IsEnabled=upload!=null&&current.CanAttachPdf&&!working;AttachButton.ToolTip=L.Text(current.CanAttachPdf?"ErpPdfMailHint":"PdfAttachBeforeDelivery");refreshButton.IsEnabled=reload!=null&&!working;progress.Visibility=working?Visibility.Visible:Visibility.Collapsed;}
    internal Task UploadPdfs(string[] files)=>UpdateReview(async()=>
    {
        if(upload==null||!current.CanAttachPdf)throw new InvalidOperationException(L.Text("PdfAttachBeforeDelivery"));
        foreach(var file in files)
            if(!string.Equals(Path.GetExtension(file),".pdf",StringComparison.OrdinalIgnoreCase)||!File.Exists(file)||new FileInfo(file).Length>Peppol.Core.PeppolAttachments.MaximumPdfBytes)
                throw new InvalidOperationException(L.Text("PdfFileLimit"));
        return await upload(files);
    });
    private Task RefreshFiles()=>UpdateReview(async()=>reload!=null?await reload():current);
    private async Task UpdateReview(Func<Task<EmailDraft>> action)
    {
        if(working)return;working=true;validReview=false;error.Text="";UpdateButtons();
        try{var updated=await action();if(!IsVisible)return;var followsDraft=ToField.Text.Trim()==current.To;current=updated;if(followsDraft||current.Document?.Environment==DeliveryEnvironment.Test)ToField.Text=current.To;validReview=true;ShowFiles();}
        catch(Exception ex){if(IsVisible)error.Text=ex.Message;}
        finally{working=false;if(IsVisible)UpdateButtons();}
    }
}
