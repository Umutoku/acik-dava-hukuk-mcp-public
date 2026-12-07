using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class CloutGuaranteeIndex
{
    internal const string Code = "CIGSLC";
    internal const string Page = "LOCCLOUTABSTRACTS";
    internal const string CanonicalPath = "/es/clout-abstracts-united-nations-convention-independent-guarantees-and-stand-letters-credit-new-york";
    private const string SymbolHost = "documents.un.org";
    private const string SymbolPath = "/symbol-explorer";
    private static readonly string[] Headers = ["Abstract", "Article(s)", "Country"];

    internal static SearchDocument? Read(byte[] bytes, CloutInstrument instrument, string number, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var canonical = html.QuerySelector("link[rel=canonical]")?.GetAttribute("href");
        if (canonical != new Uri(instrument.Address, CanonicalPath).AbsoluteUri && canonical != instrument.Address.AbsoluteUri)
            throw CloutInstrumentIndex.Changed();

        var tables = html.QuerySelectorAll("article table")
            .Where(table => table.QuerySelector("tr")?.Children.Select(CellText).SequenceEqual(Headers) == true)
            .Take(2).ToArray();
        if (tables is not [var index])
            throw CloutInstrumentIndex.Changed();

        var marker = $" (No. {number})";
        var matching = index.QuerySelectorAll("tr").Skip(1)
            .Where(row => row.Children.Length > 0 && CellText(row.Children[0]).EndsWith(marker, StringComparison.Ordinal))
            .Take(2).ToArray();
        if (matching.Length == 0)
            return null;
        if (matching is not [var row] || row.Children.Length != Headers.Length)
            throw CloutInstrumentIndex.Changed();

        var cells = row.Children;
        var links = cells[0].QuerySelectorAll("a[href]");
        if (links.Length != 1 || CellText(cells[0]) != CellText(links[0]) + marker ||
            !Uri.TryCreate(links[0].GetAttribute("href"), UriKind.Absolute, out var link) ||
            link.Scheme != Uri.UriSchemeHttps || link.IdnHost != SymbolHost || link.AbsolutePath != SymbolPath ||
            !link.IsDefaultPort || link.UserInfo.Length != 0 || link.Fragment.Length != 0 ||
            ExplorerQuery().Match(Uri.UnescapeDataString(link.Query)) is not { Success: true } query ||
            query.Groups["issue"].Value != query.Groups["itemIssue"].Value)
            throw CloutInstrumentIndex.Changed();

        var jurisdiction = CellText(cells[2]);
        var articles = CellText(cells[1]);
        if (jurisdiction.Length is < 1 or > 120 || articles.Length > 400)
            throw CloutInstrumentIndex.Changed();

        return CloutInstrumentIndex.Document(instrument, number, $"CLOUT {number} · {jurisdiction}", articles,
            jurisdiction, query.Groups["issue"].Value, "", link.AbsoluteUri, retrievedAt);
    }

    private static string CellText(IElement cell) => RegulatorPublicationMarkup.Compact(cell.TextContent);

    [GeneratedRegex(@"\A\?s=A/CN\.9/SER\.C/ABSTRACTS/(?<issue>[1-9][0-9]{0,4})&i=A/CN\.9/SER\.C/ABSTRACTS/(?<itemIssue>[1-9][0-9]{0,4})_[1-9][0-9]{0,15}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ExplorerQuery();
}
