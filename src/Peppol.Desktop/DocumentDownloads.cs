using System.IO;
using System.Windows;
using System.Windows.Controls;
using Peppol.Contracts;
namespace Peppol.Desktop;

public static class DocumentDownloads
{
    public static ArtifactView? Original(DocumentDetail detail)=>detail.Artifacts.FirstOrDefault(x=>x.Kind=="Original");
    public static ArtifactView? Transmitted(DocumentDetail detail)=>detail.Document.Direction=="Outgoing"?detail.Artifacts.FirstOrDefault(x=>x.Kind=="Transmission"):null;
    public static IReadOnlyList<ArtifactView> Pdfs(DocumentDetail detail)=>detail.Artifacts.Where(x=>x.Kind=="NavisionPdf"||x.Kind=="RenderingV2"||x.Kind=="Rendering"&&!detail.Artifacts.Any(a=>a.Kind=="RenderingV2")).OrderBy(x=>x.Kind=="NavisionPdf"?0:1).ThenBy(x=>x.Name).ThenBy(x=>x.Id).ToArray();
    public static string PdfLabel(ArtifactView file)=>L.Text(file.Kind=="NavisionPdf"?"DownloadAttachedPdf":"DownloadRenderedPdf");
    public static string FileName(DocumentDetail detail,ArtifactView file)
    {
        // Keep recognizable document references without permitting path components.
        var number=new string(detail.Document.Number.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.');
        if(number.Length==0)number=detail.Document.Id.ToString("N");if(number.Length>100)number=number[..100];
        return file.Kind switch{"Original"=>number+"-original.xml","CorrectedXml"=>number+"-corrected.xml","Transmission"=>number+"-transmitted.xml","Rendering" or "RenderingV2"=>number+"-ubl-rendering.pdf",_=>Path.GetFileName(file.Name)};
    }
    public static Button MenuButton(DocumentDetail detail,Action<ArtifactView?> save,Action? showEmbedded=null)
    {
        var menu=new ContextMenu();
        void Add(string label,ArtifactView? file,string hint){var item=new MenuItem{Header=L.Text(label),IsEnabled=file!=null,ToolTip=L.Text(hint)};item.Click+=(_,_)=>save(file);menu.Items.Add(item);}
        Add("DownloadXml",Original(detail),"DownloadOriginalHint");if(detail.Document.Direction=="Incoming"){var embedded=new MenuItem{Header=L.Text("EmbeddedDocuments"),IsEnabled=showEmbedded!=null};embedded.Click+=(_,_)=>showEmbedded?.Invoke();menu.Items.Add(embedded);menu.Items.Add(new Separator());}if(detail.Document.Direction=="Outgoing")Add("DownloadTransmittedXml",Transmitted(detail),"DownloadTransmittedHint");
        if(detail.Artifacts.FirstOrDefault(x=>x.Kind=="CorrectedXml") is {} corrected &&
           detail.Document.State is not (DocumentState.Imported or DocumentState.Invalid or DocumentState.NeedsAttention or DocumentState.Deleted))
            Add("DownloadCorrectedXml",corrected,"DownloadCorrectedXmlHint");
        menu.Items.Add(new Separator());
        foreach(var file in Pdfs(detail).Where(x=>x.Kind=="NavisionPdf"))
        {
            var item=new MenuItem{Header=L.Text("DownloadAttachedPdf")+" · "+file.Name,ToolTip=L.Text("DownloadPdfHint")};
            item.Click+=(_,_)=>save(file);menu.Items.Add(item);
        }
        var pdf=new MenuItem{Header=L.Text("DownloadRenderedPdf"),IsEnabled=Original(detail)!=null,ToolTip=L.Text("DownloadNewPdfHint")};pdf.Click+=(_,_)=>save(null);menu.Items.Add(pdf);
        Button? button=null;button=Ui.Button("DownloadDocument",()=>{menu.PlacementTarget=button;menu.IsOpen=true;},false,"Download");button.ContextMenu=menu;return button;
    }
}
