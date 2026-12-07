using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class EdpbNationalDecisionRegister
{
    private const string Publisher = "European Data Protection Board";
    private const string RegisterPath = "/registers/register-of-consistency-and-of-accountability-tools/national-decisions-or-measures-taken_en";
    private const string Scope = "edpb-national-decisions-register-page";
    private const string Container = "#view-cm-overview-national-decisions__main-content";
    private const string Teasers = ".view-cm-overview-national-decisions__row";
    private const string PdfMediaType = "application/pdf";
    private const int PageSize = 10;

    private static readonly Uri Register = new($"https://{OfficialBudgetHosts.Edpb}{RegisterPath}");

    internal static Uri PageAddress(int page) => page == 1 ? Register : new UriBuilder(Register)
    {
        Query = FormattableString.Invariant($"page={page - 1}")
    }.Uri;

    internal static SearchPage Parse(SearchRequest request, byte[] bytes, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var page = html.QuerySelector(Container) ?? throw EuDecisionSearchClient.Changed();
        var teasers = page.QuerySelectorAll(Teasers)
            .Select(teaser => (Element: teaser, Documents: ReadDocuments(teaser)))
            .Where(teaser => teaser.Documents.Length != 0).ToArray();
        if (teasers.Length == 0) throw EuDecisionSearchClient.Changed();

        var query = SearchText.FoldTurkish(request.Query);
        var records = teasers.Select(teaser => ReadRecord(teaser.Element, teaser.Documents, query, request.Filters, retrievedAt))
            .OfType<SearchDocument>().DistinctBy(document => document.Id).ToArray();
        var hasMore = html.QuerySelector("main .pager__item--next a[href]") is not null;
        return new SearchPage(records, records.Length, PageSize, SearchScope: Scope,
            TotalKnown: false, HasMore: hasMore, IncompleteReason: EuDecisionSearchClient.ScopeNote);
    }

    private static SearchDocument? ReadRecord(IElement teaser, Attachment[] documents, string query, SearchFilters filters,
        DateTimeOffset retrievedAt)
    {
        var title = Field(teaser, ".consistency-mechanism-teaser__title");
        if (title.Length == 0) return null;

        var preferred = documents.FirstOrDefault(attachment => Contains(attachment.Label, query));
        if (!Contains(title, query) && preferred is null) return null;

        var document = preferred ?? documents[0];
        var dateIso = teaser.QuerySelector(".consistency-mechanism-teaser__date-value time[datetime]")?.GetAttribute("datetime");
        DateOnly? registerDate = dateIso is { Length: >= 10 } && RegulatorPublicationMarkup.TryDay(dateIso[..10], out var day) ? day : null;
        if (!EuDecisionSearchClient.InRange(registerDate, filters)) return null;

        var reference = Reference(title) ?? Reference(document.Label) ?? "";
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "edpb-listed-national-decision-or-measure",
            ["recordPublisher"] = Publisher,
            ["publicationVersion"] = PublicationVersion(document.Url),
            ["documentUrl"] = document.Url.AbsoluteUri,
            ["registryUrl"] = Register.AbsoluteUri
        };
        if (reference.Length != 0) details["nationalReference"] = reference;
        if (registerDate is not null) details["registerDate"] = EuDecisionSearchClient.Value(registerDate);
        var country = Field(teaser, ".consistency-mechanism-teaser__competent-sa-value .member-country-token__code");
        if (country.Length == 2 && country.All(char.IsAsciiLetter)) details["competentCountry"] = country.ToUpperInvariant();
        AddOtherLinks(teaser, details, document, documents);

        var id = $"{EuDecisionSearchClient.EdpbSource}:{EuDecisionSearchClient.DocumentKey(document.Url)}";
        return new SearchDocument(id, EuDecisionSearchClient.EdpbSource, title, document.Url.AbsoluteUri,
            "", "", reference, "", retrievedAt, State: EuDecisionSearchClient.LinkedDocument)
        { Details = details };
    }

    private static Attachment[] ReadDocuments(IElement teaser) => teaser.QuerySelectorAll(".file__title a[href][type]")
        .Where(anchor => anchor.GetAttribute("type") == PdfMediaType)
        .Select(anchor => new { Url = RegulatorPublicationMarkup.SameHostAddress(Register, anchor, DocumentPath()),
            Label = RegulatorPublicationMarkup.Compact(anchor.TextContent) })
        .Where(item => item.Url is not null)
        .Select(item => new Attachment(item.Url!, item.Label))
        .DistinctBy(item => item.Url).ToArray();

    private static void AddOtherLinks(IElement teaser, Dictionary<string, string> details, Attachment document, Attachment[] documents)
    {
        var related = teaser.QuerySelectorAll(".consistency-mechanism-teaser__related-links-value a[href]")
            .Select(anchor => RegulatorPublicationMarkup.SameHostAddress(Register, anchor, RelatedBoardDocumentPath()))
            .FirstOrDefault(address => address is not null);
        if (related is not null) details["relatedBoardDocumentUrl"] = related.AbsoluteUri;

        var number = 1;
        foreach (var alternate in documents.Where(attachment => attachment != document))
            details[FormattableString.Invariant($"additionalDocumentUrl{number++}")] = alternate.Url.AbsoluteUri;
    }

    private static string? Reference(string text)
    {
        var identified = NationalReference().Match(text);
        if (identified.Success) return identified.Value.ToUpperInvariant();
        var inquiry = InquiryReference().Match(text);
        return inquiry.Success ? inquiry.Groups[1].Value : null;
    }

    private static bool Contains(string text, string query)
    {
        if (ExactReferenceQuery().IsMatch(query))
            return string.Equals(Reference(text), query, StringComparison.OrdinalIgnoreCase);
        return SearchText.FoldTurkish(text).Contains(query, StringComparison.Ordinal);
    }

    private static string PublicationVersion(Uri url) => url.AbsolutePath.Contains("redacted", StringComparison.OrdinalIgnoreCase)
        ? "redacted-public" : "published-copy";

    private static string Field(IElement parent, string selector) =>
        RegulatorPublicationMarkup.Compact(parent.QuerySelector(selector)?.TextContent ?? "");

    private sealed record Attachment(Uri Url, string Label);

    [GeneratedRegex(@"^/system/files/[0-9]{4}-[0-9]{2}/[\p{L}\p{N}_ .%()\-]+\.pdf$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentPath();

    [GeneratedRegex(@"^/documents/edpb-(?:binding|urgent-binding)-decisions/[a-z0-9-]+_en$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RelatedBoardDocumentPath();

    [GeneratedRegex(@"\b(?:IN|SAN)-[0-9]+-[0-9]+(?:-[0-9]+)?\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex NationalReference();

    [GeneratedRegex(@"\bInquiry\s+([0-9]+-[0-9]+-[0-9]+)\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex InquiryReference();

    [GeneratedRegex(@"^(?:(?:in|san)-[0-9]+-[0-9]+(?:-[0-9]+)?|[0-9]+-[0-9]+-[0-9]+)$", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ExactReferenceQuery();
}
