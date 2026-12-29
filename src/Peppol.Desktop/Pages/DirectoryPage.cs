using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace Peppol.Desktop;

public sealed class DirectoryPage : UserControl
{
    private readonly DirectoryClient client;
    internal TextBox Company { get; } = new();
    internal TextBox Identifier { get; } = new();
    internal TextBox Country { get; } = new() { MaxLength = 2, Width = 100 };
    internal ComboBox Source { get; } = new() { MinWidth = 205 };
    internal DataGrid Results { get; } = new();
    private readonly TextBlock notice = new() { TextWrapping = TextWrapping.Wrap, Foreground = Ui.Brush("Muted"), Margin = new Thickness(0, 10, 0, 12) };
    private readonly TextBlock totals = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.Brush("Muted") };
    private readonly TextBlock empty = new() { Text = L.Text("DirectoryStart"), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30), Foreground = Ui.Brush("Muted") };
    private readonly ScrollViewer details = new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly ProgressBar progress = new() { IsIndeterminate = true, Height = 3, Visibility = Visibility.Collapsed };
    private readonly Button search;
    private readonly Button previous;
    private readonly Button next;
    private readonly Button copy;
    private readonly Button browser;
    private CancellationTokenSource? pending;
    private long revision;
    private int page;
    private DirectoryQuery? displayedQuery;

    public DirectoryPage() : this(new DirectoryClient()) { }

    internal DirectoryPage(DirectoryClient directoryClient)
    {
        client = directoryClient;
        var layout = new DockPanel();
        Content = layout;
        var top = new StackPanel();
        DockPanel.SetDock(top, Dock.Top);
        layout.Children.Add(top);
        top.Children.Add(new Border
        {
            Child = new TextBlock { Text = L.Text("DirectoryHint"), TextWrapping = TextWrapping.Wrap, Foreground = Ui.Brush("Ink") },
            Padding = new Thickness(15), Background = Ui.Color("#EDF3FF"), CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 4, 0, 16)
        });
        var filters = new Grid();
        foreach (var width in new[] { new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        void Field(int column, string label, FrameworkElement input)
        {
            var host = new StackPanel { Margin = new Thickness(0, 0, 12, 0) };
            host.Children.Add(new TextBlock { Text = L.Text(label), FontSize = 11, Foreground = Ui.Brush("Muted"), Margin = new Thickness(0, 0, 0, 5) });
            input.SetValue(AutomationProperties.NameProperty, L.Text(label));
            host.Children.Add(input);
            Grid.SetColumn(host, column);
            filters.Children.Add(host);
        }
        Field(0, "DirectoryCompany", Company);
        Field(1, "Identifier", Identifier);
        Field(2, "DirectoryCountry", Country);
        Field(3, "DirectorySource", Source);
        Source.ItemsSource = new[] { L.Text("DirectoryPublic"), L.Text("DirectoryTest") };
        Source.SelectedIndex = 0;
        Identifier.ToolTip = "9938:LU00000101";
        Country.ToolTip = "LU, BE, DE, FR…";
        top.Children.Add(filters);
        var actions = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        search = Ui.Button("DirectorySearch", async () => await Search(0), true, "Search");
        actions.Children.Add(search);
        actions.Children.Add(Ui.Button("ResetFilters", () => { Company.Clear(); Identifier.Clear(); Country.Clear(); Invalidate(); }, false, "Close"));
        top.Children.Add(actions);
        top.Children.Add(notice);
        top.Children.Add(progress);
        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(footer);
        browser = Ui.Button("DirectoryBrowser", () => RunAction(() =>
        {
            if (Results.SelectedItem is DirectoryEntry row && displayedQuery != null)
                Process.Start(new ProcessStartInfo(displayedQuery.BrowserUri(row.Identifier).AbsoluteUri) { UseShellExecute = true });
        }), false, "Link");
        copy = Ui.Button("DirectoryCopy", () => RunAction(() =>
        {
            if (Results.SelectedItem is DirectoryEntry row) { Clipboard.SetText(row.Identifier); notice.Text = L.Text("DirectoryCopied"); }
        }), false, "Document");
        next = Ui.Button("Next", async () => await Search(page + 1), false, "Right");
        previous = Ui.Button("Previous", async () => await Search(page - 1), false, "Left");
        foreach (var button in new[] { browser, copy, next, previous }) { DockPanel.SetDock(button, Dock.Right); footer.Children.Add(button); button.IsEnabled = false; }
        footer.Children.Add(totals);
        details.Height = 220;
        details.Margin = new Thickness(0, 12, 0, 0);
        details.SetValue(AutomationProperties.NameProperty, L.Text("DirectoryDetails"));
        DockPanel.SetDock(details, Dock.Bottom);
        layout.Children.Add(details);
        Results.Columns.Add(new DataGridTextColumn { Header = L.Text("DirectoryCompany"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 180 });
        Results.Columns.Add(new DataGridTextColumn { Header = L.Text("Identifier"), Binding = new Binding("Identifier"), Width = 220 });
        Results.Columns.Add(new DataGridTextColumn { Header = L.Text("DirectoryCountry"), Binding = new Binding("Country"), Width = 90 });
        Results.Columns.Add(new DataGridTextColumn { Header = L.Text("DirectoryLocation"), Binding = new Binding("Location"), Width = 220 });
        var resultsHost = new Grid();
        resultsHost.Children.Add(Results);
        resultsHost.Children.Add(empty);
        layout.Children.Add(new Border { Child = resultsHost, Background = Ui.Color("#FFFFFF"), CornerRadius = new CornerRadius(12), Padding = new Thickness(5) });
        Results.SelectionChanged += (_, _) =>
        {
            var selected = Results.SelectedItem as DirectoryEntry;
            details.Content = selected==null?null:DirectoryPresentation.Create(selected);
            copy.IsEnabled = browser.IsEnabled = selected != null;
        };
        Company.TextChanged += (_, _) => Invalidate();
        Identifier.TextChanged += (_, _) => Invalidate();
        Country.TextChanged += (_, _) => Invalidate();
        Source.SelectionChanged += (_, _) => Invalidate();
        KeyDown += async (_, e) => { if (e.Key == Key.Enter && e.OriginalSource is TextBox { AcceptsReturn: false }) { e.Handled = true; await Search(0); } };
        Unloaded += (_, _) => CancelPending();
    }

    private void RunAction(Action action)
    {
        try { action(); }
        catch (Exception) { notice.Text = L.Text("DirectoryActionError"); }
    }

    internal void CancelPending()
    {
        revision++;
        if (pending != null) { pending.Cancel(); pending.Dispose(); pending = null; notice.Text = L.Text("DirectoryCancelled"); }
        search.IsEnabled = true;
        progress.Visibility = Visibility.Collapsed;
    }

    private void Invalidate()
    {
        CancelPending();
        displayedQuery = null;
        page = 0;
        Results.ItemsSource = null;
        details.Content=null;
        totals.Text = notice.Text = "";
        next.IsEnabled = previous.IsEnabled = copy.IsEnabled = browser.IsEnabled = false;
        empty.Text = L.Text("DirectoryStart");
        empty.Visibility = Visibility.Visible;
    }

    internal async Task Search(int requestedPage)
    {
        if (pending != null) return;
        var query = new DirectoryQuery(Company.Text.Trim(), Identifier.Text.Trim(), Country.Text.Trim(), Source.SelectedIndex == 1, requestedPage);
        try { query.SearchUri(); }
        catch (ArgumentException ex) { notice.Text = ex.Message; return; }
        var current = ++revision;
        var cancellation = new CancellationTokenSource();
        pending = cancellation;
        search.IsEnabled = next.IsEnabled = previous.IsEnabled = false;
        progress.Visibility = Visibility.Visible;
        notice.Text = L.Text("DirectorySearching");
        try
        {
            var result = await client.Search(query, cancellation.Token);
            if (revision != current) return;
            Show(result, query);
        }
        catch (OperationCanceledException) { if (revision == current) notice.Text = L.Text("DirectoryTimeout"); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            if (revision == current)
                notice.Text = ex is HttpRequestException ? ex.Message : L.Text("DirectoryInvalidResponse");
        }
        finally
        {
            if (revision == current)
            {
                pending = null;
                cancellation.Dispose();
                progress.Visibility = Visibility.Collapsed;
                search.IsEnabled = true;
                // A failed page request can be retried with the same filters.
                if (displayedQuery != null) previous.IsEnabled = page > 0;
            }
        }
    }

    internal void Show(DirectoryResult result, DirectoryQuery query)
    {
        displayedQuery = query;
        page = result.Page;
        Results.ItemsSource = result.Entries;
        details.Content=null;
        empty.Text = L.Text("DirectoryEmpty");
        empty.Visibility = result.Entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var first = result.Total == 0 ? 0 : page * DirectoryQuery.PageSize + 1;
        totals.Text = string.Format(L.Text("DirectoryResults"), first, page * DirectoryQuery.PageSize + result.Used, result.Total);
        previous.IsEnabled = page > 0;
        next.IsEnabled = result.Used > 0 && (page + 1) * DirectoryQuery.PageSize < Math.Min(result.Total, 1000);
        notice.Text = L.Text(query.Test ? "DirectoryTest" : "DirectoryPublic") + " · " + L.Text("UpdatedAt") + " " + DateTime.Now.ToString("t", ModernDatePicker.Culture(L.Language));
        if (result.Total > 1000) notice.Text += " · " + L.Text("DirectoryLimit");
    }

    internal void Preview(bool populated)
    {
        Country.Text = "LU";
        var entries = populated ? new[]
        {
            new DirectoryEntry("Beispielunternehmen S.A. (DEMO)", "9938:LU00000000", "LU", "Luxembourg", "DEMO",["urn:oasis:names:specification:ubl:schema:xsd:Invoice-2::Invoice##urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0::2.1","urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2::CreditNote##urn:cen.eu:en16931:2017#compliant#urn:fdc:peppol.eu:2017:poacc:billing:3.0::2.1"],["https://example.invalid"],"DEMO"),
            new DirectoryEntry("Example Services S.à r.l. (DEMO)", "9938:LU00000001", "LU", "Esch-sur-Alzette", "DEMO · Peppol BIS Billing 3.0")
        } : Array.Empty<DirectoryEntry>();
        Show(new DirectoryResult(entries, entries.Length, entries.Length, 0), new DirectoryQuery("", "", "LU", false));
        if (populated) Results.SelectedIndex = 0;
    }
}
