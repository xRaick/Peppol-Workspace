using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Peppol.Contracts;
namespace Peppol.Desktop;

public static class DocumentPresentation
{
    public static (string Background,string Foreground) Palette(DocumentState state,string business="")=>
        business=="BusinessRejected"||state is DocumentState.Invalid or DocumentState.Rejected?("#FDEBEC","#A52537"):
        state is DocumentState.NeedsAttention or DocumentState.OutcomeUnknown or DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient?("#FFF3D9","#805000"):
        state is DocumentState.Delivered or DocumentState.Received or DocumentState.EmailAccepted?("#E6F5ED","#176647"):
        state is DocumentState.Imported or DocumentState.Deleted?("#EEF1F6","#475569"):("#EAF0FF","#244FA8");
    internal static bool HasInboxStatus(DocumentView document)=>
        document is {Direction:"Incoming",Kind:"Invoice",State:DocumentState.Received};
    public static string StatusLabel(DocumentView document)=>HasInboxStatus(document)
        ?L.Text(document.InboxProcessed?"InboxProcessed":"InboxUnprocessed")
        :L.State(document.State);
    public static (string Background,string Foreground) Palette(DocumentView document)=>
        HasInboxStatus(document)&&!document.InboxProcessed?("#EAF0FF","#244FA8"):Palette(document.State,document.BusinessStatus);
    public static Border Badge(DocumentView document)
    {
        var colors=Palette(document);
        return new Border{Background=Ui.Color(colors.Background),CornerRadius=new CornerRadius(6),Padding=new Thickness(10,6,10,6),HorizontalAlignment=HorizontalAlignment.Left,Child=Text(StatusLabel(document),13,colors.Foreground,true)};
    }
    private static TextBlock Text(string text,double size=13,string color="#19243A",bool bold=false)=>new(){Text=text,FontSize=size,Foreground=Ui.Color(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Top};
    private static StackPanel Stack()=>new(){Margin=new Thickness(0,0,0,4)};
    private static ScrollViewer Scroll(FrameworkElement content)=>new(){Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(16),VerticalContentAlignment=VerticalAlignment.Top};
    private static Border Card(FrameworkElement content,string background="#FFFFFF")=>new(){Background=Ui.Color(background),BorderBrush=Ui.Color("#E1E7F0"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(18),Margin=new Thickness(0,0,0,14),Child=content};
    private static void Heading(Panel panel,string key){var title=Text(L.Text(key),16,bold:true);title.Margin=new Thickness(0,0,0,12);panel.Children.Add(title);}
    private static string Date(string value)=>DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date.ToString("d",ModernDatePicker.Culture(L.Language)):value;
    private static string Number(string value)=>decimal.TryParse(value,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number)?number.ToString("N2",ModernDatePicker.Culture(L.Language)):value;
    private static void Pair(Panel panel,string key,string value,bool money=false)
    {
        if(string.IsNullOrWhiteSpace(value))return;
        var grid=new Grid{Margin=new Thickness(0,4,0,4)};grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(165)});grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.Children.Add(Text(L.Text(key),12,"#52627A"));var result=Text(money?Number(value):value,13,bold:key=="PayableAmount");Grid.SetColumn(result,1);grid.Children.Add(result);panel.Children.Add(grid);
    }
    private static Expander Raw(string raw)=>new(){Header=L.Text("TechnicalDetails"),Margin=new Thickness(0,10,0,0),Content=new TextBox{Text=raw,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=260,FontFamily=new FontFamily("Consolas"),FontSize=12}};
    public static FrameworkElement Invoice(DocumentDetail detail)
    {
        var panel=Stack();var invoice=detail.Invoice;
        var header=Stack();header.Children.Add(Text(L.Text(detail.Document.Kind)+" · "+detail.Document.Number,25,bold:true));header.Children.Add(Text(L.Text("RenderingNotice"),12,"#52627A"));
        if(detail.Document.Environment==DeliveryEnvironment.Test)header.Children.Add(Text(L.Text("TestOriginalNotice"),12,"#805000"));panel.Children.Add(Card(header,"#F0F5FF"));
        if(invoice==null)
        {
            var fallback=Stack();Heading(fallback,"PreviewUnavailable");fallback.Children.Add(Text(detail.Preview.Length>0?detail.Preview:L.Text("NoPreview")));panel.Children.Add(Card(fallback));return Scroll(panel);
        }
        var metadata=Stack();Heading(metadata,"InvoiceData");Pair(metadata,"IssueDate",Date(invoice.IssueDate));Pair(metadata,"DueDate",Date(invoice.DueDate));Pair(metadata,"Currency",invoice.Currency);foreach(var field in invoice.References)Pair(metadata,field.Label,field.Value);panel.Children.Add(Card(metadata));
        var parties=new UniformGrid{Columns=2};
        void Party(string label,InvoiceParty party)
        {
            var body=Stack();Heading(body,label);body.Children.Add(Text(party.Name,16,bold:true));body.Children.Add(Text(party.Address));Pair(body,"Identifier",party.Identifier);Pair(body,"VatNumber",party.Vat);if(party.Contact.Length>0)body.Children.Add(Text(party.Contact,12,"#52627A"));var card=Card(body);card.Margin=new Thickness(0,0,label=="Supplier"?12:0,14);parties.Children.Add(card);
        }
        Party("Supplier",invoice.Supplier);Party("Customer",invoice.Customer);panel.Children.Add(parties);
        var items=Stack();Heading(items,"InvoiceLines");
        var table=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,ItemsSource=invoice.Lines,MaxHeight=420,MinHeight=80,HeadersVisibility=DataGridHeadersVisibility.Column};
        foreach(var column in new[]{("LineNumber","Number",55d),("Description","Description",-1d),("Quantity","Quantity",80d),("Unit","Unit",65d),("UnitPrice","Price",100d),("NetAmount","Net",100d),("VatRate","VatRate",70d)})
        {
            var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.Wrap));
            var binding=new System.Windows.Data.Binding(column.Item2);if(column.Item2 is "Price" or "Net" or "Quantity" or "VatRate")binding.Converter=new InvoiceNumberConverter(column.Item2 is "Price" or "Net");
            table.Columns.Add(new DataGridTextColumn{Header=L.Text(column.Item1),Binding=binding,Width=column.Item3<0?new DataGridLength(1,DataGridLengthUnitType.Star):new DataGridLength(column.Item3),ElementStyle=style});
        }
        items.Children.Add(table);panel.Children.Add(Card(items));
        var totals=Stack();Heading(totals,"InvoiceTotals");foreach(var field in invoice.Totals)Pair(totals,field.Label,field.Value,field.Label!="TaxBreakdown"&&field.Label!="TaxAmount");panel.Children.Add(Card(totals,"#F0F8F4"));
        if(invoice.Payment.Count>0){var payment=Stack();Heading(payment,"Payment");foreach(var field in invoice.Payment)Pair(payment,field.Label,field.Value);panel.Children.Add(Card(payment));}
        if(invoice.Notes.Count>0){var notes=Stack();Heading(notes,"Notes");foreach(var note in invoice.Notes){var text=Text(note);text.Margin=new Thickness(0,0,0,8);notes.Children.Add(text);}panel.Children.Add(Card(notes));}
        return Scroll(panel);
    }
    public static FrameworkElement Validation(string report,DeliveryEnvironment environment,bool canRepairXml=false)
    {
        var panel=Stack();panel.Children.Add(Card(Text(L.Text(canRepairXml?"XmlRepairValidationIntro":"ValidationIntro"),13,"#52627A"),"#F0F5FF"));
        try
        {
            if(string.IsNullOrWhiteSpace(report)){panel.Children.Add(Card(Text(L.Text("NoValidation"))));return Scroll(panel);}
            using var json=JsonDocument.Parse(report);var items=json.RootElement.ValueKind==JsonValueKind.Array?json.RootElement.EnumerateArray().ToArray():[json.RootElement];
            for(var i=0;i<items.Length;i++)
            {
                var item=items[i];var valid=item.GetProperty("Valid").GetBoolean();var body=Stack();
                var source=ReportSource(item);
                var heading=source switch
                {
                    "Original"=>"ValidationOriginal", "Corrected"=>"ValidationCorrected",
                    "Transmission"=>environment==DeliveryEnvironment.Test?"ValidationTestCopy":"ValidationTransmission",
                    _=>items.Length==2&&environment==DeliveryEnvironment.Test?(i==0?"ValidationOriginal":"ValidationTestCopy"):"ValidationRun"
                };
                Heading(body,heading);body.Children.Add(Text(L.Text(valid?"ValidationPassed":"ValidationFailed"),18,valid?"#176647":"#A52537",true));
                Pair(body,"RuleVersion",item.GetProperty("RuleVersion").GetString()??"");
                foreach(var issue in item.GetProperty("Issues").EnumerateArray())
                {
                    string V(string key)=>issue.TryGetProperty(key,out var value)?value.ToString():"";
                    var message=Stack();message.Children.Add(Text(V("Severity")+" · "+V("Code"),13,"#A52537",true));message.Children.Add(Text(V("Message")));if(V("Location").Length>0)message.Children.Add(Raw(V("Location")));body.Children.Add(Card(message,"#FFF5EF"));
                }
                panel.Children.Add(Card(body,valid?"#F0F8F4":"#FFF1F2"));
            }
        }
        catch(Exception ex)when(ex is JsonException or InvalidOperationException or KeyNotFoundException){panel.Children.Add(Card(Text(L.Text(report.StartsWith("PeppolPdf",StringComparison.Ordinal)?report:"ValidationUnparsed"))));}
        panel.Children.Add(Raw(report));return Scroll(panel);
    }
    private static string? ReportSource(JsonElement report)=>report.TryGetProperty("Source",out var source)?source.GetString():null;
    public static FrameworkElement History(IReadOnlyList<HistoryView> events)
    {
        var panel=Stack();if(events.Count==0)panel.Children.Add(Card(Text(L.Text("NoHistory"))));
        foreach(var entry in events.OrderByDescending(x=>x.TimestampUtc))
        {
            var body=Stack();var action=L.Text("History."+entry.Action);if(action=="History."+entry.Action)action=entry.Action;
            var failure=entry.Action.Contains("fail",StringComparison.OrdinalIgnoreCase)||entry.Action.Contains("reject",StringComparison.OrdinalIgnoreCase);
            var success=entry.Action is "Document received" or "Delivery confirmed" or "Accepted by mail server";
            body.Children.Add(Text(entry.TimestampUtc.ToLocalTime().ToString("g",ModernDatePicker.Culture(L.Language))+" · "+entry.Actor,12,"#52627A"));var title=Text(action,16,failure?"#A52537":success?"#176647":"#244FA8",true);title.Margin=new Thickness(0,7,0,7);body.Children.Add(title);
            if(entry.Action=="Validation completed")
            {
                try
                {
                    using var report=JsonDocument.Parse(entry.Details);var reports=report.RootElement.EnumerateArray().ToArray();
                    var hasCorrected=reports.Any(item=>ReportSource(item)=="Corrected");
                    var passed=reports.Where(item=>!hasCorrected||ReportSource(item)!="Original").All(item=>item.GetProperty("Valid").GetBoolean());
                    body.Children.Add(Text(L.Text(passed?"ValidationPassed":"ValidationFailed")));
                }
                catch(Exception ex)when(ex is JsonException or InvalidOperationException or KeyNotFoundException){body.Children.Add(Text(L.Text("TechnicalDetails")));}
            }
            else
            {
                try{using var data=JsonDocument.Parse(entry.Details);if(data.RootElement.ValueKind==JsonValueKind.Object){foreach(var property in data.RootElement.EnumerateObject().Where(x=>x.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False).Take(12))Pair(body,property.Name,property.Name.Equals("url",StringComparison.OrdinalIgnoreCase)?L.Text("LinkArchived"):property.Value.ToString());}else body.Children.Add(Text(L.Text("TechnicalDetails")));}
                catch(JsonException){if(entry.Details.Length>0)body.Children.Add(Text(entry.Details.Length>600?entry.Details[..600]+"…":entry.Details));}
            }
            if(entry.Details.Length>0)body.Children.Add(Raw(entry.Details));var card=Card(body);card.BorderThickness=new Thickness(4,1,1,1);card.BorderBrush=Ui.Color(failure?"#C84555":success?"#238761":"#4C78DC");panel.Children.Add(card);
        }
        return Scroll(panel);
    }
}
internal sealed class InvoiceNumberConverter(bool money):System.Windows.Data.IValueConverter
{
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>decimal.TryParse(value?.ToString(),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var number)?number.ToString(money?"N2":"0.####",ModernDatePicker.Culture(L.Language)):value?.ToString()??"";
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>throw new NotSupportedException();
}
