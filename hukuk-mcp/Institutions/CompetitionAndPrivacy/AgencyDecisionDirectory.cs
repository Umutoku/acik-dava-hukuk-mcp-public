using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed record AgencyDecisionEntry(
    Uri Document, string Title, string Number, string Date, string? PublishedOn = null, string? DecisionType = null);

internal sealed record AgencyDecisionDirectory(IReadOnlyList<AgencyDecisionEntry> Entries, int Total, bool HasMore, bool Incomplete = false)
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] DateFormats = ["d.M.yyyy", "d/M/yyyy", "d-M-yyyy"];
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.NonBacktracking);
    private static readonly Regex CompetitionTotal = new(@"^\s*Toplam\s*:\s*(?<total>[0-9.]+)\b", RegexOptions.NonBacktracking);
    private static readonly Regex KvkkTotal = new(@"^\s*Toplam\s*:\s*(?<total>[0-9.]+)\s+sonuç\s+bulundu\.?\s*$", RegexOptions.NonBacktracking);
    private static readonly Regex SummaryCitation = new(
        @"(?<date>[0-9]{1,2}[./-][0-9]{1,2}[./-][0-9]{4})\s+tarih(?:li|inde)?\s+(?:ve\s+)?(?<number>[0-9]{4}/[0-9]{1,9})\s+sayili\s+karar\s+ozeti\s*[.!]?\s*$",
        RegexOptions.NonBacktracking);

    internal static AgencyDecisionDirectory ReadCompetition(byte[] bytes, Uri address)
    {
        using var page = Parse(bytes);
        var directory = page.QuerySelector("#kararList") ?? throw AgencyDecisionSearchClient.Changed();
        var total = ReadTotal(CompetitionTotal, directory.QuerySelector(".yazi01"));
        var entries = new List<AgencyDecisionEntry>();
        foreach (var record in directory.QuerySelectorAll("table.yantablo1"))
        {
            var anchor = record.QuerySelector("a[href*='Karar?kararId=']");
            var link = Link(address, anchor);
            var number = RequiredCell(record, "Karar Sayısı");
            var title = Compact(anchor?.TextContent);
            if (title.Length == 0 || !AgencyDecisionSearchClient.IsCompetitionNumber(number))
                throw AgencyDecisionSearchClient.Changed();

            var publicationDate = Cell(record, "Yayımlanma Tarihi");
            entries.Add(new(link, LimitTitle(title), number.ToUpperInvariant(),
                Date(RequiredCell(record, "Karar Tarihi")), publicationDate is null ? null : Date(publicationDate),
                Cell(record, "Karar Türü")));
        }
        return Checked(entries, total, ContainsNextPage(directory, address), false);
    }

    internal static AgencyDecisionDirectory ReadKvkk(byte[] bytes, Uri address)
    {
        using var page = Parse(bytes);
        var directory = page.QuerySelector("main .members") ?? throw AgencyDecisionSearchClient.Changed();
        var total = ReadTotal(KvkkTotal, page.QuerySelector("main .search__title"));
        var entries = new List<AgencyDecisionEntry>();
        var incomplete = false;
        foreach (var record in directory.QuerySelectorAll(".members__item-meta"))
        {
            var title = Compact(record.QuerySelector("h2")?.TextContent);
            var citation = SummaryCitation.Match(SearchText.FoldTurkish(title));
            var anchor = record.QuerySelector("a.read-more[href]");
            if (!citation.Success || !TryLink(address, anchor, out var link) ||
                !link.AbsolutePath.EndsWith("/" + citation.Groups["number"].Value.Replace('/', '-'), StringComparison.Ordinal))
            {
                incomplete = true;
                continue;
            }
            entries.Add(new(link, LimitTitle(title), citation.Groups["number"].Value, Date(citation.Groups["date"].Value)));
        }
        return Checked(entries, total, ContainsNextPage(page.QuerySelector("main")!, address), incomplete);
    }

    private static AgencyDecisionDirectory Checked(List<AgencyDecisionEntry> entries, int total, bool hasMore, bool incomplete)
    {
        if (entries.Count > total || entries.Count > 50 ||
            entries.Select(record => record.Document).Distinct().Count() != entries.Count)
            throw AgencyDecisionSearchClient.Changed();
        return new(entries, total, hasMore, incomplete);
    }

    private static AngleSharp.Html.Dom.IHtmlDocument Parse(byte[] bytes)
    {
        try { return new HtmlParser().ParseDocument(Utf8.GetString(bytes)); }
        catch (DecoderFallbackException) { throw AgencyDecisionSearchClient.Changed(); }
    }

    private static string Date(string input)
    {
        if (!DateOnly.TryParseExact(input, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw AgencyDecisionSearchClient.Changed();
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static int ReadTotal(Regex pattern, IElement? marker)
    {
        var match = pattern.Match(marker?.TextContent ?? "");
        if (!match.Success || !int.TryParse(match.Groups["total"].Value.Replace(".", "", StringComparison.Ordinal),
                NumberStyles.None, CultureInfo.InvariantCulture, out var total))
            throw AgencyDecisionSearchClient.Changed();
        return total;
    }

    private static bool ContainsNextPage(IElement area, Uri address)
    {
        var current = PageNumber(address);
        return area.QuerySelectorAll(".pagination a[href]").Any(anchor =>
            Uri.TryCreate(address, anchor.GetAttribute("href"), out var link) &&
            link.Scheme == Uri.UriSchemeHttps && link.IdnHost == address.IdnHost &&
            link.AbsolutePath == address.AbsolutePath && PageNumber(link) > current);
    }

    private static int PageNumber(Uri address)
    {
        foreach (var parameter in address.Query.TrimStart('?').Split('&'))
        {
            const string label = "page=";
            if (parameter.StartsWith(label, StringComparison.Ordinal) &&
                int.TryParse(parameter.AsSpan(label.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var page))
                return page;
        }
        return 1;
    }

    private static string RequiredCell(IElement record, string label) =>
        Cell(record, label) ?? throw AgencyDecisionSearchClient.Changed();

    private static string? Cell(IElement record, string label)
    {
        var values = record.QuerySelectorAll("th").Where(th => Compact(th.TextContent).TrimEnd(':', ' ') == label)
            .Select(th => Compact(th.NextElementSibling?.TextContent)).ToArray();
        if (values.Length == 0 || values is [""])
            return null;
        if (values is not [var value] || value.Length > 140)
            throw AgencyDecisionSearchClient.Changed();
        return value;
    }

    private static string Compact(string? text) => Spaces.Replace(text ?? "", " ").Trim();

    private static string LimitTitle(string value)
    {
        const int maximum = 512;
        if (value.Length <= maximum)
            return value;
        return value[..(char.IsHighSurrogate(value[maximum - 2]) ? maximum - 2 : maximum - 1)] + "…";
    }

    private static Uri Link(Uri address, IElement? anchor) =>
        TryLink(address, anchor, out var link) ? link : throw AgencyDecisionSearchClient.Changed();

    private static bool TryLink(Uri address, IElement? anchor, [NotNullWhen(true)] out Uri? link)
    {
        link = null;
        return anchor?.GetAttribute("href") is { Length: > 0 } href &&
            Uri.TryCreate(address, href, out link) && link.IdnHost == address.IdnHost &&
            OfficialInstitutionAddresses.OfficialPublicRequest(link);
    }
}
