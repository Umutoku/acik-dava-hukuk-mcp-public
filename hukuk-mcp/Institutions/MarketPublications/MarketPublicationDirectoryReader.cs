using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class MarketPublicationDirectoryReader
{
    internal static bool TryTurkishDate(string input, out DateOnly date) =>
        DateOnly.TryParseExact(input, ["d MMMM yyyy", "dd MMMM yyyy"], CultureInfo.GetCultureInfo("tr-TR"),
            DateTimeStyles.None, out date) && date.Year is >= 1990 and <= 2200;

    internal static MarketPublicationDirectory ReadTspb(byte[] bytes, Uri index, MarketPublicationKind kind)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var directory = html.QuerySelector(".kartlar") ?? throw MarketPublicationSearchClient.Changed();
        var expected = kind == MarketPublicationKind.Circular ? "Genelge " : "Genel Mektup ";
        var acceptedPaths = kind == MarketPublicationKind.Circular ? CircularPath() : LetterPath();
        var cards = directory.QuerySelectorAll("a.kart-liste");
        if (cards.Length is 0 or > 300)
            throw MarketPublicationSearchClient.Changed();

        var rows = new List<MarketPublicationRecord>();
        foreach (var card in cards)
        {
            var columns = card.QuerySelector(".sol")?.Children;
            if (columns is not { Length: >= 3 } ||
                !Flat(columns[0]).StartsWith(expected, StringComparison.OrdinalIgnoreCase))
                continue;
            var number = Flat(columns[0])[expected.Length..];
            var title = Flat(columns[1]);
            var dateText = RegulatorPublicationMarkup.Compact(string.Concat(columns[2].ChildNodes
                .Where(node => node.NodeType == NodeType.Text).Select(node => node.TextContent)));
            var address = RegulatorPublicationMarkup.SameHostAddress(index, card, acceptedPaths);
            if (!MarketPublicationQuery.IsPositiveNumber(number) || title.Length is < 3 or > 512 ||
                !TryTurkishDate(dateText, out var date) || address is null)
                continue;
            rows.Add(new(number, date, title, address));
        }

        if (rows.Count == 0 || rows.Select(row => row.Number).Distinct(StringComparer.Ordinal).Count() != rows.Count)
            throw MarketPublicationSearchClient.Changed();
        return new(rows, kind == MarketPublicationKind.GeneralLetter || rows.Count != cards.Length ||
            html.QuerySelector(".pagination a.next, .sayfalama a.next, nav a[rel='next']") is not null);
    }

    internal static Uri? TspbDocument(byte[] bytes, MarketPublicationRecord row)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var title = Flat(html.QuerySelector("h1"));
        if (title.Length == 0 && html.QuerySelector("link[rel='canonical']") is { } canonical &&
            canonical.GetAttribute("href") == row.Address.AbsoluteUri)
        {
            const string publisherSuffix = " · " + MarketPublicationAddresses.TspbPublisher;
            var windowTitle = RegulatorPublicationMarkup.Compact(html.Title ?? "");
            if (windowTitle.EndsWith(publisherSuffix, StringComparison.Ordinal))
                title = windowTitle[..^publisherSuffix.Length];
        }
        if (title.Length == 0 || SearchText.FoldTurkish(title) != SearchText.FoldTurkish(row.Title))
            throw MarketPublicationSearchClient.Unverified();
        return html.QuerySelector("a.pdf-indir[href]") is { } download
            ? RegulatorPublicationMarkup.SameHostAddress(row.Address, download, TspbPdfPath()) ??
                throw MarketPublicationSearchClient.Unverified()
            : null;
    }

    private static string Flat(IElement? element) => RegulatorPublicationMarkup.Compact(element?.TextContent ?? "");

    [GeneratedRegex(@"\A/genelgeler/[a-z0-9-]{1,240}/\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CircularPath();

    [GeneratedRegex(@"\A/genel_mektuplar/[a-z0-9-]{1,240}/\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LetterPath();

    [GeneratedRegex(@"\A/wp-content/uploads/[0-9]{4}/(?:0[1-9]|1[0-2])/[\p{L}\p{M}0-9 ._()\-]{1,240}\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TspbPdfPath();
}
