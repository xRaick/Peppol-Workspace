using System.Windows;
using System.Windows.Controls;
namespace Peppol.Desktop;

internal sealed record DirectoryDocumentType(string Name,string Profile,string Format,string Version,string Customization,string Raw)
{
    public static DirectoryDocumentType Parse(string raw)
    {
        var marker=raw.IndexOf("##",StringComparison.Ordinal);
        if(marker<0)return new(L.Text("DirectoryUnknownType"),"","","","",raw);
        var syntax=raw[..marker];var separator=syntax.LastIndexOf("::",StringComparison.Ordinal);
        var kind=separator>=0?syntax[(separator+2)..]:"";
        var tail=raw[(marker+2)..];var versionAt=tail.LastIndexOf("::",StringComparison.Ordinal);
        var customization=versionAt>=0?tail[..versionAt]:tail;
        var version=versionAt>=0?tail[(versionAt+2)..]:"";
        var name=kind switch{"Invoice"=>L.Text("Invoice"),"CreditNote"=>L.Text("CreditNote"),_=>kind.Length>0?kind:L.Text("DirectoryUnknownType")};
        var profile=customization=="urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0"?"Peppol BIS Billing 3.0":"";
        var format=syntax.StartsWith("urn:oasis:names:specification:ubl:schema:xsd:",StringComparison.Ordinal)?"UBL":"";
        return new(name,profile,format,version,customization,raw);
    }
}

internal static class DirectoryPresentation
{
    public static FrameworkElement Create(DirectoryEntry entry)
    {
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});body.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.6,GridUnitType.Star)});
        TextBlock Text(string text,int size=13,bool bold=false)=>new(){Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Foreground=Ui.Brush("Ink"),Margin=new Thickness(0,0,0,7)};
        void Card(Panel content,string color="#FFFFFF"){var column=body.Children.Count;var card=new Border{Child=content,Background=Ui.Color(color),BorderBrush=Ui.Brush("Line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Margin=new Thickness(0,0,column==0?12:0,10)};Grid.SetColumn(card,column);body.Children.Add(card);}
        var company=new StackPanel();company.Children.Add(Text(entry.Name,19,true));
        void Field(Panel panel,string label,string value){if(!string.IsNullOrWhiteSpace(value))panel.Children.Add(Text(L.Text(label)+": "+value));}
        Field(company,"Identifier",entry.Identifier);Field(company,"DirectoryCountry",entry.Country);Field(company,"DirectoryLocation",entry.Location);
        foreach(var website in entry.Websites??[])Field(company,"DirectoryWebsite",website);
        Field(company,"DirectoryAdditional",entry.AdditionalInfo);Card(company);
        var types=new StackPanel();types.Children.Add(Text(L.Text("DirectoryDocumentTypes"),16,true));types.Children.Add(Text(L.Text("DirectorySupportNotice")));
        if(entry.DocumentTypes is not {Count:>0})types.Children.Add(Text(L.Text("DirectoryNoTypes")));
        foreach(var raw in entry.DocumentTypes??[])
        {
            var type=DirectoryDocumentType.Parse(raw);var item=new StackPanel();item.Children.Add(Text(type.Name,16,true));
            Field(item,"DirectoryProfile",type.Profile);Field(item,"DirectoryFormat",string.Join(" ",new[]{type.Format,type.Version}.Where(x=>x.Length>0)));
            var technical=new StackPanel();Field(technical,"DirectoryCustomization",type.Customization);
            var source=Ui.Text(type.Raw,true);source.FontFamily=new System.Windows.Media.FontFamily("Consolas");source.FontSize=11;source.MaxHeight=140;technical.Children.Add(source);
            item.Children.Add(new Expander{Header=L.Text("TechnicalDetails"),Content=technical,Margin=new Thickness(0,5,0,0)});
            types.Children.Add(new Border{Child=item,Background=Ui.Color("#F0F5FF"),CornerRadius=new CornerRadius(8),Padding=new Thickness(12),Margin=new Thickness(0,6,0,6)});
        }
        Card(types);
        return body;
    }
}
