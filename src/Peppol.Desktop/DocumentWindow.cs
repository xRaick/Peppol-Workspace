using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using Peppol.Contracts;
namespace Peppol.Desktop;

public sealed class DocumentWindow:DialogWindow
{
    public Action<Guid>? LogsRequested;
    public bool DocumentDeleted{get;private set;}
    private readonly ApiClient api;private readonly Guid id;private readonly bool admin;
    private readonly ContentControl header=new();private readonly WrapPanel workflow=new(){Margin=new Thickness(0,0,0,8)};private readonly TextBlock notice=new(){TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Muted"),Margin=new Thickness(0,0,0,10)};private readonly TabControl tabs=new();
    private readonly DispatcherTimer validationRefresh=new(){Interval=TimeSpan.FromSeconds(3)};
    private DocumentDetail? current;
    private bool running;
    public DocumentWindow(ApiClient client,Guid documentId,bool isAdmin)
    {
        api=client;id=documentId;admin=isAdmin;Width=1160;Height=850;MinWidth=960;MinHeight=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;Title=L.Text("OpenDocument");
        var layout=new DockPanel{Margin=new Thickness(20)};foreach(var element in new FrameworkElement[]{header,workflow,notice}){DockPanel.SetDock(element,Dock.Top);layout.Children.Add(element);}layout.Children.Add(tabs);Content=layout;Loaded+=async(_,_)=>await Run(Load);
        validationRefresh.Tick+=async(_,_)=>{if(IsActive)await Run(Load,background:true);};
        Closed+=(_,_)=>validationRefresh.Stop();
    }
    private async Task Run(Func<Task> action,bool background=false)
    {
        if(running)return;
        running=true;
        header.IsEnabled=workflow.IsEnabled=false;
        if(!background){notice.Text=L.Text("Working");notice.Visibility=Visibility.Visible;}
        try
        {
            await action();
            if(current is {CanRepairXml:true,ValidationPending:not true} detail&&IsActive)
                await ReviewXmlCorrections(detail.Document,()=>IsActive&&IsVisible);
        }
        catch(Exception ex)
        {
            if(IsVisible)
            {
                notice.Text=ex.Message;notice.Visibility=Visibility.Visible;
                if(!background)Prompt.Show(this,ex.Message);
            }
        }
        finally
        {
            running=false;
            header.IsEnabled=workflow.IsEnabled=true;
            validationRefresh.Interval=TimeSpan.FromSeconds(
                current is {Document.State:DocumentState.Imported,ValidationPending:false}?15:3);
            validationRefresh.IsEnabled=IsVisible&&current is {Document.Direction:"Outgoing"} detail&&
                (detail.ValidationPending==true||detail.Document.State==DocumentState.Imported||
                 (detail.CanRepairXml&&!api.XmlCorrections.WasReviewed(id)));
        }
    }
    private async Task Save(DocumentDetail detail,ArtifactView? artifact)
    {
        await Run(async()=>
        {
            var file=artifact??await api.Post<ArtifactView>($"documents/{id}/render-pdf",new PdfRenderingRequest(L.Language));
            await Ui.SaveFile(this,api,$"documents/{id}/artifacts/{file.Id}",DocumentDownloads.FileName(detail,file));await Load();
        });
    }
    private async Task ChoosePdfs(bool append)
    {
        if(!append&&!Prompt.Confirm(this,L.Text("ReplacePdfFilesConfirm")))return;
        var picker=new OpenFileDialog{Filter="PDF (*.pdf)|*.pdf",Multiselect=true};
        if(picker.ShowDialog(this)!=true)return;
        await api.AttachPdfs(id,picker.FileNames,peppol:true,append:append);
        await Load();
        tabs.SelectedIndex=tabs.Items.Count-1;
        notice.Text=L.Text("PeppolPdfValidationQueued");
        notice.Visibility=Visibility.Visible;
    }

    private async Task ReviewXmlCorrections(DocumentView document,Func<bool>? mayOffer=null)
    {
        var message=await api.XmlCorrections.Review(api,this,document,mayOffer);
        if(message==null||!IsVisible)return;
        await Load();
        tabs.SelectedIndex=1;
        notice.Text=message;
        notice.Visibility=Visibility.Visible;
    }

    private FrameworkElement OutgoingPdfs(DocumentDetail detail,IReadOnlyList<ArtifactView> attachments)
    {
        var layout=new DockPanel{Margin=new Thickness(16)};
        var heading=new TextBlock
        {
            Text=L.Text(attachments.Count==0?"NoOutgoingPdfs":"OutgoingPdfsHint"),
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(0,0,0,12)
        };
        DockPanel.SetDock(heading,Dock.Top);
        layout.Children.Add(heading);
        var grid=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,ItemsSource=attachments};
        grid.Columns.Add(new DataGridTextColumn{Header=L.Text("FileName"),Binding=new System.Windows.Data.Binding("Name"),Width=new DataGridLength(3,DataGridLengthUnitType.Star)});
        grid.Columns.Add(new DataGridTextColumn{Header=L.Text("FileSize"),Binding=new System.Windows.Data.Binding("Length"){StringFormat="N0"},Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
        var save=Ui.Button("ExportFile",async()=>{if(grid.SelectedItem is ArtifactView file)await Save(detail,file);},true,"Download");
        save.IsEnabled=false;
        save.HorizontalAlignment=HorizontalAlignment.Right;
        save.Margin=new Thickness(0,12,0,0);
        grid.SelectionChanged+=(_,_)=>save.IsEnabled=grid.SelectedItem is ArtifactView;
        DockPanel.SetDock(save,Dock.Bottom);
        layout.Children.Add(save);
        layout.Children.Add(grid);
        return layout;
    }

    private async Task Load()
    {
        var detail=await api.Get<DocumentDetail>($"documents/{id}");if(!IsVisible)return;current=detail;
        var selected=tabs.SelectedIndex;Title=detail.Document.Number;workflow.Children.Clear();tabs.Items.Clear();var more=new ContextMenu();var state=detail.Document.State;
        notice.Text=detail.Document.RequiresPeppol?L.Text("LegacyPeppolOnly"):detail.PartnerPeppolOnly?L.Text("PeppolOnlyHint"):state==DocumentState.Submitted?L.Text("PendingDeliveryExplanation"):"";notice.Visibility=notice.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        if(detail.RecipientSimulation||detail.Document.LookupSimulated){notice.Text=L.Text(detail.RecipientSimulation?"SimulationDocumentNotice":"SimulationHistoricalNotice")+"\n"+notice.Text;notice.Visibility=Visibility.Visible;}
        if(detail.Document.LookupSimulated&&!detail.RecipientSimulation&&state==DocumentState.RecipientMissing)notice.Text=L.Text("SimulationDisabledRecheck")+"\n"+notice.Text;
        var recipientEmail=InvoiceEmailMessage(detail);
        if(recipientEmail.Length>0){notice.Text=string.Join("\n",new[]{notice.Text,recipientEmail}.Where(line=>line.Length>0));notice.Visibility=Visibility.Visible;}
        void Secondary(string key,Func<Task> action){var item=new MenuItem{Header=L.Text(key)};item.Click+=async(_,_)=>await Run(action);more.Items.Add(item);}
        void Action(string key,string route)=>workflow.Children.Add(Ui.Button(key,async()=>await Run(async()=>{await api.Post<Peppol.Contracts.ActionResult>($"documents/{id}/{route}",new{});await Load();})));
        if(DocumentPresentation.HasInboxStatus(detail.Document))
        {
            var processed=!detail.Document.InboxProcessed;
            workflow.Children.Add(Ui.Button(processed?"MarkInboxProcessed":"ReopenInboxInvoice",async()=>await Run(async()=>
            {
                await api.Put<Peppol.Contracts.ActionResult>($"documents/{id}/inbox-processing",new InboxProcessingUpdate(processed));
                await Load();
            }),processed,processed?"Check":"Refresh"));
        }
        if(detail.Document.Direction=="Outgoing")
        {
            if(detail.CanDelete)Secondary("DeleteDraft",async()=>
            {
                if(!Prompt.Confirm(this,L.Text("DeleteDraftConfirm")+"\n\n"+detail.Document.Number))return;
                await api.Post<Peppol.Contracts.ActionResult>($"documents/{id}/delete",new DeleteApproval(true));DocumentDeleted=true;Close();
            });
            if(state==DocumentState.Ready&&!detail.RecipientSimulation)workflow.Children.Add(Ui.Button("Send",async()=>await Run(async()=>
            {
                var current=await api.Get<DocumentDetail>($"documents/{id}");
                if(current.Document.State!=DocumentState.Ready){await Load();return;}
                var source=SendConfirmationWindow.Source(current);
                var transmission=await api.Download($"documents/{id}/artifacts/{source.Id}");var recipient=SendConfirmationWindow.ReadRecipient(current,transmission);
                var dialog=new SendConfirmationWindow(current,recipient,Peppol.Core.PeppolAttachments.Read(transmission)){Owner=this};
                if(dialog.ShowDialog()==true)await api.Post<Peppol.Contracts.ActionResult>($"documents/{id}/send",new SendApproval(true,source.Id,source.Sha256));
                await Load();
            }),true));
            if(state==DocumentState.RecipientMissing&&(!detail.Document.LookupSimulated||detail.RecipientSimulation)&&!detail.Document.RequiresPeppol&&!detail.PartnerPeppolOnly)workflow.Children.Add(Ui.Button("Email",async()=>await Run(async()=>{var emailRoute=$"documents/{id}/email?language={L.Language}";var draft=await api.Get<EmailDraft>(emailRoute);var dialog=new EmailWindow(draft,async paths=>{await api.AttachPdfs(id,paths,peppol:false);return await api.Get<EmailDraft>(emailRoute);},()=>api.Get<EmailDraft>(emailRoute)){Owner=this};if(dialog.ShowDialog()==true)await api.Post<Peppol.Contracts.ActionResult>($"documents/{id}/email",dialog.Approval!);await Load();}),true));
            if(state is DocumentState.Imported or DocumentState.Invalid or DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient)Action("Validate","validate");
            if(ShowsXmlRepair(state))
                workflow.Children.Add(Ui.Button("ReviewXmlCorrections",async()=>await Run(()=>ReviewXmlCorrections(detail.Document)),false,"Check"));
            if(state is DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient)workflow.Children.Add(Ui.Button("CheckRecipient",async()=>await Run(async()=>
            {
                await api.Post<Peppol.Contracts.ActionResult>($"documents/{id}/lookup",new{});
                var checkedDetail=await api.Get<DocumentDetail>($"documents/{id}");
                await Load();
                var effective=checkedDetail.Document.Environment==DeliveryEnvironment.Test?checkedDetail.Document.Sender:checkedDetail.Document.Recipient;
                var result=LookupMessage(checkedDetail);
                var email=InvoiceEmailMessage(checkedDetail);
                notice.Text=string.Join("\n",new[]{result+" · "+effective,email}.Where(line=>line.Length>0));notice.Visibility=Visibility.Visible;
                Prompt.Show(this,string.Join("\n\n",new[]{result,email,L.Text("Identifier")+": "+effective,
                    L.Text(checkedDetail.Document.Environment==DeliveryEnvironment.Test?"SendTestRouting":"SendLiveRouting")}.Where(line=>line.Length>0)));
            })));
            if(detail.CanAttachPdf)
            {
                workflow.Children.Add(Ui.Button("AddPdfFiles",async()=>await Run(()=>ChoosePdfs(append:true)),false,"Upload"));
                if(detail.Artifacts.Any(file=>file.Kind=="NavisionPdf"))Secondary("ReplacePdfFiles",()=>ChoosePdfs(append:false));
            }
            if(admin&&state is DocumentState.OutcomeUnknown or DocumentState.Rejected)Secondary("AllowResend",async()=>{var dialog=new ReasonWindow{Owner=this};if(dialog.ShowDialog()==true){await api.Post<Peppol.Contracts.ActionResult>($"admin/documents/{id}/allow-resend",new ResendApproval(true,dialog.Reason));await Load();}});
        }
        workflow.Visibility=workflow.Children.Count==0?Visibility.Collapsed:Visibility.Visible;
        Secondary("ExportEvidence",async()=>{await Ui.SaveFile(this,api,$"documents/{id}/evidence",$"evidence-{id:N}.zip");await Load();});
        if(admin){var logs=new MenuItem{Header=L.Text("Logs")};logs.Click+=(_,_)=>{Close();LogsRequested?.Invoke(id);};more.Items.Add(logs);}
        header.Content=DocumentHeader.Create(detail,DocumentDownloads.MenuButton(detail,file=>_ = Save(detail,file),()=>tabs.SelectedIndex=4),more,()=>_ = Run(Load));
        tabs.Items.Add(new TabItem{Header=L.Text("Preview"),Content=DocumentPresentation.Invoice(detail)});tabs.Items.Add(new TabItem{Header=L.Text("Validation"),Content=DocumentPresentation.Validation(detail.Validation,detail.Document.Environment,detail.CanRepairXml)});tabs.Items.Add(new TabItem{Header=L.Text("History"),Content=DocumentPresentation.History(detail.History)});
        var files=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,ItemsSource=detail.Artifacts,Margin=new Thickness(0,8,0,8)};
        foreach(var column in new[]{("FileName","Name"),("FileKind","Kind"),("FileSize","Length"),("SHA-256","Sha256")})files.Columns.Add(new DataGridTextColumn{Header=L.Text(column.Item1),Binding=new System.Windows.Data.Binding(column.Item2),Width=new DataGridLength(column.Item2=="Name"?2:column.Item2=="Sha256"?3:1,DataGridLengthUnitType.Star)});
        var panel=new DockPanel();var export=Ui.Button("ExportFile",async()=>{if(files.SelectedItem is ArtifactView file)await Run(async()=>{await Ui.SaveFile(this,api,$"documents/{id}/artifacts/{file.Id}",file.Name);await Load();});});export.IsEnabled=false;files.SelectionChanged+=(_,_)=>export.IsEnabled=files.SelectedItem is ArtifactView;DockPanel.SetDock(export,Dock.Bottom);panel.Children.Add(export);panel.Children.Add(files);tabs.Items.Add(new TabItem{Header=L.Text("Files"),Content=panel});if(detail.Document.Direction=="Incoming")tabs.Items.Add(new TabItem{Header=L.Text("EmbeddedDocuments"),Content=new ReceivedAttachmentsView(api,id)});if(detail.Document.Direction=="Outgoing")
        {
            var pdfs=detail.Artifacts.Where(file=>file.Kind=="NavisionPdf").ToArray();
            tabs.Items.Add(new TabItem{Header=L.Text("OutgoingPdfs")+" ("+pdfs.Length+")",Content=OutgoingPdfs(detail,pdfs)});
        }
        tabs.SelectedIndex=selected>=0&&selected<tabs.Items.Count?selected:0;
    }
    internal static string LookupMessage(DocumentDetail detail)=>(detail.Document.LookupSimulated?L.Text("SimulationLookupLabel")+"\n\n":"")+L.Text(detail.Document.State switch
    {
        DocumentState.Ready=>"LookupSupported",
        DocumentState.RecipientMissing=>detail.Document.RequiresPeppol||detail.PartnerPeppolOnly?"LookupMissingRestricted":"LookupMissing",
        DocumentState.UnsupportedRecipient=>"LookupUnsupported",
        _=>"LookupChanged"
    });
    internal static bool ShowsXmlRepair(DocumentState state) =>
        state is DocumentState.Imported or DocumentState.Invalid or DocumentState.Ready or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient or DocumentState.NeedsAttention;

    internal static string InvoiceEmailMessage(DocumentDetail detail)
    {
        if(detail.Document.Direction!="Outgoing"||detail.Document.State is not (DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient))return "";
        if(detail.PartnerInvoiceEmail.Length==0)return L.Text("PartnerInvoiceEmailMissing");
        var message=string.Format(L.Text("PartnerInvoiceEmailResult"),detail.PartnerInvoiceEmail);
        return detail.Document.Environment==DeliveryEnvironment.Test?message+"\n"+L.Text("PartnerInvoiceEmailTestNote"):message;
    }
}
