using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class KgkStandardIndex
{
    private const string Content = ".v2-page-content";
    private const string Heading = ".v2-page-title";
    private const string PublisherAttachmentPrefix = "href:";

    internal static LaborPublication[] Versions(Uri root, byte[] bytes)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var content = page.QuerySelector(Content) ?? throw LaborStandardsSearchClient.Changed();
        var entries = content.QuerySelectorAll("a[data-href]").Select(anchor => ReadVersion(root, anchor))
            .Where(row => row is not null).Cast<LaborPublication>().OrderByDescending(row => row.VersionYear).ToArray();
        if (entries.Length is < 1 or > 100 || entries.DistinctBy(row => row.VersionYear).Count() != entries.Length)
            throw LaborStandardsSearchClient.Changed();
        return entries;
    }

    internal static LaborPublication[] ReadSet(LaborPublication version, byte[] bytes)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        if (page.QuerySelector(Heading) is not { } heading || ReadTitleYear(heading) != version.VersionYear)
            throw LaborStandardsSearchClient.Changed();
        var content = page.QuerySelector(Content) ?? throw LaborStandardsSearchClient.Changed();
        var (from, to) = ReadPeriod(content, version.VersionYear);
        var entries = content.QuerySelectorAll("table tr").Select(row => ReadStandard(version, row, from, to))
            .Where(row => row is not null).Cast<LaborPublication>().DistinctBy(row => (row.Number, row.Address)).ToArray();
        return entries.Length is > 0 and <= 250 ? entries : throw LaborStandardsSearchClient.Changed();
    }

    private static LaborPublication? ReadVersion(Uri root, IElement anchor)
    {
        var year = ReadTitleYear(anchor);
        if (year is null || !TryAddress(root, anchor.GetAttribute("data-href"), out var address))
            return null;
        var pathYear = SetPath().Match(address.AbsolutePath).Groups["year"].Value;
        if (!LaborPublicationQuery.TryStandardYear(pathYear, out var encodedYear) || encodedYear != year)
            return null;
        return new(pathYear, LaborPublication.StandardSet, RegulatorPublicationMarkup.Compact(anchor.TextContent),
            address, VersionYear: year, Index: root);
    }

    private static LaborPublication? ReadStandard(LaborPublication version, IElement row, DateOnly? from, DateOnly? to)
    {
        var cells = row.Children.Where(cell => cell.LocalName == "td").ToArray();
        if (cells.Length != 2 || LaborPublicationQuery.StandardCode(cells[0].TextContent.Trim()) is not { } number ||
            cells[1].QuerySelector("a[href]") is not { } anchor)
            return null;
        var href = anchor.GetAttribute("href");
        if (href?.StartsWith(PublisherAttachmentPrefix, StringComparison.Ordinal) == true)
            href = "/" + href[PublisherAttachmentPrefix.Length..].TrimStart('/');
        if (!TryAddress(version.Address, href, out var address) || !AssetPath().IsMatch(Uri.UnescapeDataString(address.AbsolutePath)))
            return null;
        var title = RegulatorPublicationMarkup.Compact(anchor.TextContent);
        if (title.Length is < 5 or > 500)
            return null;
        return new($"{number}:{address.AbsolutePath}", LaborPublication.Standard, title, address, number, VersionYear: version.VersionYear,
            Index: version.Address, PeriodFrom: from, PeriodTo: to);
    }

    private static (DateOnly?, DateOnly?) ReadPeriod(IElement content, int? year)
    {
        foreach (var node in content.Children.Take(10).Where(element => element.LocalName == "p"))
        {
            var match = AccountingPeriod().Match(SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(node.TextContent)));
            if (match.Success && RegulatorPublicationMarkup.TryDay(match.Groups["from"].Value, out var from) &&
                RegulatorPublicationMarkup.TryDay(match.Groups["to"].Value, out var to) && from.Year == year && to.Year == year &&
                from <= to)
                return (from, to);
        }
        return (null, null);
    }

    private static int? ReadTitleYear(IElement title) =>
        LaborPublicationQuery.TryStandardYear(SetTitle().Match(
            SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(title.TextContent))).Groups["year"].Value, out var year)
            ? year : null;

    private static bool TryAddress(Uri origin, string? href, out Uri address)
    {
        address = origin;
        if (href is not { Length: > 0 and <= 900 } || !Uri.TryCreate(origin, href, out var candidate) ||
            !LaborPublicationAddresses.IsOfficialHttps(candidate) ||
            candidate.IdnHost is not (OfficialBudgetHosts.Kgk or OfficialBudgetHosts.KgkAlias))
            return false;
        var decoded = Uri.UnescapeDataString(candidate.AbsolutePath);
        if (decoded.Contains('\\') || decoded.Any(char.IsControl) || decoded.Split('/').Any(segment => segment is "." or ".."))
            return false;
        address = candidate;
        return true;
    }

    [GeneratedRegex(@"\Atds\s+(?<year>[12][0-9]{3})\s+seti\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SetTitle();

    [GeneratedRegex(@"\A/DynamicContentDetail/[1-9][0-9]{0,8}/TDS-(?<year>[12][0-9]{3})-Seti\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex SetPath();

    [GeneratedRegex(@"\A/Portalv2Uploads/files/(?:[\p{L}\p{M}\p{N} _().\-]+/){0,25}[\p{L}\p{M}\p{N} _().,\-]+\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex AssetPath();

    [GeneratedRegex(@"(?<from>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s*[-–]\s*(?<to>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s+hesap donemi",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AccountingPeriod();
}
