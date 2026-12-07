using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class CloutInstrumentIndex
{
    private const string IssueHost = "docs.un.org";
    private const string AbstractSymbol = "A/CN.9/SER.C/ABSTRACTS/";
    private const string HybridSeries = "HYB";
    private const string Publisher = "United Nations Commission on International Trade Law";
    private static readonly string[] Headers = ["CLOUT number", "Case title", "Articles", "Jurisdiction"];
    internal static SearchDocument? Read(byte[] bytes, CloutInstrument instrument, string number, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        VerifyCanonical(html, instrument);
        var index = FindIndex(html);
        var entry = FindEntry(index, number);
        if (entry is null)
            return null;

        var cells = entry.Children;
        var title = CellText(cells[1]);
        var articles = CellText(cells[2]);
        var jurisdiction = CellText(cells[3]);
        if (title.Length is < 1 or > 450 || articles.Length > 400 || jurisdiction.Length is < 1 or > 120)
            throw Changed();

        var (publicationNumber, series, documentUrl) = ReadIssue(cells[0], instrument, number);
        return Document(instrument, number, title, articles, jurisdiction, publicationNumber, series, documentUrl, retrievedAt);
    }

    private static void VerifyCanonical(IDocument html, CloutInstrument instrument)
    {
        var linkedAddress = html.QuerySelector("link[rel=canonical]")?.GetAttribute("href");
        if (!Uri.TryCreate(linkedAddress, UriKind.Absolute, out var canonical) || canonical != instrument.Address ||
            canonical.UserInfo.Length != 0 || canonical.Fragment.Length != 0)
            throw Changed();
    }

    private static IElement FindIndex(IDocument html)
    {
        var tables = html.QuerySelectorAll("article table")
            .Where(table => table.QuerySelector("tr")?.Children
                .Select(CellText).SequenceEqual(Headers) == true)
            .Take(2).ToArray();
        if (tables is not [var index])
            throw Changed();

        foreach (var lineBreak in index.QuerySelectorAll("br"))
            lineBreak.Replace(html.CreateTextNode(" "));
        return index;
    }

    private static IElement? FindEntry(IElement index, string number)
    {
        var rows = index.QuerySelectorAll("tr");
        if (rows.Length < 2) throw Changed();
        var matched = rows.Skip(1)
            .Where(row => row.Children.Length > 0 && CellText(row.Children[0]) == number)
            .Take(2).ToArray();
        if (matched.Length == 0) return null;
        if (matched is not [var entry] || entry.Children.Length != 4)
            throw Changed();
        return entry;
    }

    private static (string Number, string Series, string Url) ReadIssue(IElement cell, CloutInstrument instrument, string number)
    {
        var link = cell.QuerySelector("a[href]")?.GetAttribute("href");
        if (!Uri.TryCreate(link, UriKind.Absolute, out var issue) || issue.Scheme != Uri.UriSchemeHttps ||
            issue.IdnHost != IssueHost || !issue.IsDefaultPort || issue.UserInfo.Length != 0 ||
            issue.Query.Length != 0 || issue.Fragment.Length != 0 ||
            IssueAddress().Match(issue.AbsolutePath) is not { Success: true } path)
            throw Changed();

        var publicationNumber = path.Groups["number"].Value;
        var series = path.Groups["series"].Value;
        if (series.Length != 0 && (publicationNumber != number || (series != instrument.Code && series != HybridSeries)))
            throw Changed();

        var symbol = Symbol(publicationNumber, series);
        var documentUrl = new Uri(issue, path.Groups["locale"].Value + "/" + symbol).AbsoluteUri;
        return (publicationNumber, series, documentUrl);
    }

    internal static SearchDocument Document(CloutInstrument instrument, string number, string title, string articles,
        string jurisdiction, string publicationNumber, string series, string documentUrl, DateTimeOffset retrievedAt)
    {
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "clout-case-abstract",
            ["proof"] = instrument.Scope,
            ["instrument"] = instrument.Code,
            ["indexUrl"] = instrument.Address.AbsoluteUri,
            ["jurisdiction"] = jurisdiction,
            ["articles"] = articles,
            ["documentUrl"] = documentUrl,
            ["abstractSymbol"] = Symbol(publicationNumber, series)
        };
        if (series.Length == 0)
            details["abstractIssue"] = publicationNumber;
        else
            details["publicationSeries"] = series;

        return new($"{CloutSearchClient.Source}:{number}", CloutSearchClient.Source, title, documentUrl,
            Publisher, "", number, "", retrievedAt)
        {
            Details = details
        };
    }

    private static string Symbol(string publicationNumber, string series) =>
        AbstractSymbol + (series.Length == 0 ? publicationNumber : $"{series}/{publicationNumber}");

    private static string CellText(IElement cell) => RegulatorPublicationMarkup.Compact(cell.TextContent);

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.CloutResponse));

    [GeneratedRegex(@"\A(?<locale>/en)?/(?:%20)?A/CN\.9/SER\.C/ABSTRACTS/(?:(?<series>[A-Z]{2,5})/)?(?<number>[1-9][0-9]{0,4})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IssueAddress();
}
