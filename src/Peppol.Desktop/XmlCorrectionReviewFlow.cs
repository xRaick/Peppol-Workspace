using System.Net.Http;
using System.Windows;
using Peppol.Contracts;

namespace Peppol.Desktop;

internal sealed class XmlCorrectionReviewFlow
{
    private readonly HashSet<Guid> reviewed=[];

    internal bool WasReviewed(Guid id)=>reviewed.Contains(id);

    internal async Task<string?> Review(ApiClient api,Window owner,DocumentView document,Func<bool>? mayOffer=null)
    {
        if(mayOffer!=null&&(WasReviewed(document.Id)||!mayOffer()))return null;

        var path=$"documents/{document.Id}/xml-corrections";
        XmlCorrectionReview review;
        try{review=await api.Get<XmlCorrectionReview>(path);}
        catch(ApiException)when(mayOffer!=null)
        {
            reviewed.Add(document.Id);
            return null;
        }
        catch(Exception ex)when(mayOffer!=null&&ex is (HttpRequestException or TaskCanceledException))
        {
            return null;
        }

        if(!owner.IsVisible||(mayOffer!=null&&(!mayOffer()||WasReviewed(document.Id))))return null;
        reviewed.Add(document.Id);
        if(review.Changes.Count==0)
        {
            if(mayOffer==null)Prompt.Show(owner,L.Text(review.Notice.Length>0?review.Notice:"XmlRepairNone"));
            return null;
        }

        var dialog=new XmlCorrectionWindow(document.Number,review,mayOffer!=null){Owner=owner};
        if(dialog.ShowDialog()!=true)return null;
        var result=await api.Post<ActionResult>(path,new XmlCorrectionApproval(true,review.SourceSha256,review.CorrectedSha256));
        return L.Text(result.Message);
    }
}
