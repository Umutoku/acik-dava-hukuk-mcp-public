using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.CivicPublicationRecords;

namespace AcikDava.HukukMcp;

internal sealed partial class YskGazetteSearchClient(OfficialTransport transport, TimeProvider clock)
{
    private const string Scope = "ysk-official-gazette-index";
    private const string ArchiveOrigin = "https://" + LegislativeSources.GazetteAlias;
    private const string PublicationDatePrefix = "yayım:";
    private const string EditionHeader = ".preview-title";
    private const string EditionContent = "#html-content";
    private const string EditionEntries = EditionContent + " .fihrist-item a[href]";
    private const int MaxIndexBytes = 1024 * 1024;
    private const int MaxDecisions = 100;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static (string? Number, DateOnly Day)? ParseQuery(string query)
    {
        if (query.StartsWith(PublicationDatePrefix, StringComparison.OrdinalIgnoreCase) &&
            SearchRequest.TryDate(query[PublicationDatePrefix.Length..].Trim(), out var publicationDay))
            return (null, publicationDay);

        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        return parts is [var number, var date] && CourtPortalSearchClient.IsCitation(number) &&
            SearchRequest.TryDate(date, out var day) ? (number, day) : null;
    }

    internal async Task<SearchPage> Search(string? number, DateOnly day, int supplement, Action authorize, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, IndexAddress(day, supplement));
        var bytes = await transport.Fetch(request, MaxIndexBytes, LegislativeSources.Html, cancellation, authorize);
        return Parse(bytes, number, day, clock.GetUtcNow(), supplement);
    }

    internal static SearchPage Parse(byte[] bytes, string? number, DateOnly publication, DateTimeOffset retrievedAt,
        int supplement = 0)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var headingText = supplement == 0 ? html.Body?.TextContent : html.QuerySelector(EditionHeader)?.TextContent;
        var heading = IssueHeading().Match(RegulatorPublicationMarkup.Compact(headingText ?? ""));
        if (!heading.Success || !DateOnly.TryParseExact(heading.Groups["day"].Value, "d MMMM yyyy", Turkish,
                DateTimeStyles.AllowWhiteSpaces, out var editionDate) || editionDate != publication ||
            PrintedSupplement(heading) != supplement ||
            (supplement > 0 && html.QuerySelector(EditionContent) is null))
            throw Changed();

        var limit = number is null ? MaxDecisions : 1;
        var matching = html.QuerySelectorAll(supplement == 0 ? "a[href]" : EditionEntries)
            .Select(link => (Link: link, Label: DecisionLabel().Match(RegulatorPublicationMarkup.Compact(link.TextContent))))
            .Where(item => item.Label.Success && (number is null || item.Label.Groups["number"].Value == number))
            .Take(limit + 1).ToArray();
        if (matching.Length > limit ||
            matching.DistinctBy(record => record.Label.Groups["number"].Value, StringComparer.Ordinal).Count() != matching.Length)
            throw Changed();

        var index = IndexAddress(publication, supplement);
        var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var issue = heading.Groups["issue"].Value;
        var rows = matching.Select(record =>
            ReadDecision(index, record.Link, record.Label, publication, issue, hash, retrievedAt, supplement)).ToArray();
        return new(rows, rows.Length, limit, SearchScope: Scope, HasMore: false);
    }

    private static SearchDocument ReadDecision(Uri index, IElement link, Match label, DateOnly publication, string issue,
        string hash, DateTimeOffset retrievedAt, int supplement)
    {
        var number = label.Groups["number"].Value;
        if (!DateOnly.TryParseExact(label.Groups["date"].Value,
                "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var decisionDate) ||
            decisionDate > publication || !number.StartsWith(decisionDate.Year.ToString("D4", CultureInfo.InvariantCulture) + "/",
                StringComparison.Ordinal))
            throw Changed();

        var address = DocumentAddress(index, link, publication, supplement);
        var details = new Dictionary<string, string>
        {
            ["proof"] = Scope,
            ["documentKind"] = ElectionDecision,
            ["indexUrl"] = index.AbsoluteUri,
            ["indexSha256"] = hash,
            ["gazetteIssue"] = issue,
            ["gazettePublishedOn"] = Iso(publication)
        };
        if (supplement > 0)
            details["gazetteSupplement"] = supplement.ToString(CultureInfo.InvariantCulture);
        if (label.Groups["annex"].Success)
            details["annexIncluded"] = "true";
        return new SearchDocument($"{CivicPublicationSearchClient.Ysk}:{number}", CivicPublicationSearchClient.Ysk,
            $"{YskPublisher} · {number}", address.AbsoluteUri, YskPublisher, "", number, Iso(decisionDate), retrievedAt)
        { Details = details };
    }

    private static int PrintedSupplement(Match heading)
    {
        if (!heading.Groups["supplement"].Success)
            return 0;
        return heading.Groups["edition"] is { Success: true, Value: var edition }
            ? int.Parse(edition, CultureInfo.InvariantCulture) : 1;
    }

    private static Uri IndexAddress(DateOnly date, int supplement) =>
        new(supplement == 0 ? ArchiveOrigin + ArchiveStem(date, 0) + ".htm" : GazetteIndex(date, supplement));

    private static string ArchiveStem(DateOnly date, int supplement) =>
        FormattableString.Invariant($"/eskiler/{date:yyyy/MM}/{date:yyyyMMdd}") +
        (supplement == 0 ? "" : FormattableString.Invariant($"M{supplement}"));

    private static Uri DocumentAddress(Uri index, IElement link, DateOnly publication, int supplement)
    {
        var prefix = ArchiveStem(publication, supplement) + "-";
        if (!Uri.TryCreate(index, link.GetAttribute("href"), out var address) || address.Scheme != Uri.UriSchemeHttps ||
            (address.IdnHost != index.IdnHost && !(supplement > 0 && address.IdnHost == LegislativeSources.GazetteAlias)) ||
            !address.IsDefaultPort || address.UserInfo.Length != 0 ||
            address.Query.Length != 0 || address.Fragment.Length != 0 ||
            !address.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal) ||
            !DocumentSuffix().IsMatch(address.AbsolutePath[prefix.Length..]))
            throw Changed();
        return address;
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.CivicPublicationIdentity));

    [GeneratedRegex(@"\b(?<day>[0-9]{1,2}\s+\p{L}+\s+[0-9]{4})\s+Tarihli\s+ve\s+(?<issue>[1-9][0-9]{0,5})\s+Sayılı\s+Resm[îi]\s+Gazete\b(?:[\s\-(]*(?:(?<edition>[1-9][0-9]?)\.\s*)?(?<supplement>Mükerrer)\b)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IssueHeading();

    [GeneratedRegex(@"\A[\s\-–—]*Yüksek Seçim Kurulunun\s+(?<date>[0-9]{1,2}/[0-9]{1,2}/[0-9]{4})\s+Tarihli\s+ve\s+(?<number>[0-9]{4}/[1-9][0-9]{0,6})\s+Sayılı\s+Kararı(?:\s+(?<annex>ve\s+Eki)(?:\s+.{1,500})?)?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionLabel();

    [GeneratedRegex(@"\A[1-9][0-9]{0,2}\.(?:pdf|htm)\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentSuffix();
}
