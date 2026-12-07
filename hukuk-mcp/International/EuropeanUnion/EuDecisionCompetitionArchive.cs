using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class EuCompetitionCartelArchive
{
    private const string Publisher = "European Commission, Directorate-General for Competition";
    private const string ArchivePath = "/antitrust-and-cartels/cartels-cases-and-statistics_en";
    private const string Scope = "eu-competition-cartels-archive";
    private const string SummaryLabel = "Summary decision";
    private const string NonConfidentialLabel = "non-confidential version";
    private const string LegacyDocumentHost = "ec.europa.eu";
    private const string JournalHost = "eur-lex.europa.eu";
    private const int PageSize = 20;

    internal static readonly Uri Index = new($"https://{OfficialBudgetHosts.EuCompetitionPolicy}{ArchivePath}");
    private static readonly Uri DocumentOrigin = new($"https://{LegacyDocumentHost}/");

    internal static SearchPage Parse(SearchRequest request, byte[] bytes, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var headings = html.QuerySelectorAll("main .ecl-accordion__content h4, main .ecl-accordion__content h5, main .ecl-accordion__content li");
        if (headings.Length == 0) throw EuDecisionSearchClient.Changed();

        var entries = ReadEntries(headings);
        if (entries.Count == 0) throw EuDecisionSearchClient.Changed();
        var records = entries
            .Where(entry => Matches(request.Query, entry))
            .GroupBy(entry => (entry.CaseNumber, entry.Title))
            .SelectMany(group => BuildRecords(group, retrievedAt))
            .Where(record => EuDecisionSearchClient.InRange(record.Date, request.Filters))
            .DistinctBy(record => record.Document.Id)
            .OrderByDescending(record => record.Date)
            .ThenBy(record => record.Document.Id, StringComparer.Ordinal)
            .ToArray();
        var rows = records.Skip((request.Page - 1) * PageSize).Take(PageSize).Select(record => record.Document).ToArray();
        return new SearchPage(rows, records.Length, PageSize, SearchScope: Scope, IncompleteReason: EuDecisionSearchClient.ScopeNote);
    }

    private static List<ArchiveEntry> ReadEntries(IEnumerable<IElement> elements)
    {
        var entries = new List<ArchiveEntry>();
        var number = "";
        var title = "";
        DateOnly? archiveDate = null;
        foreach (var element in elements)
        {
            var text = RegulatorPublicationMarkup.Compact(element.TextContent);
            switch (element.LocalName)
            {
                case "h4":
                    if (text.Length == 0) continue;
                    var heading = CaseHeading().Match(text);
                    number = heading.Success ? heading.Groups[1].Value : "";
                    title = heading.Success ? heading.Groups[2].Value : "";
                    archiveDate = null;
                    break;
                case "h5":
                    archiveDate = RegulatorPublicationMarkup.TryDay(text, out var day) ? day : null;
                    break;
                case "li" when number.Length != 0:
                    AddDocuments(entries, element, text, number, title, archiveDate);
                    break;
            }
        }
        return entries;
    }

    private static void AddDocuments(List<ArchiveEntry> entries, IElement item, string text, string number, string title, DateOnly? date)
    {
        var isSummary = text.StartsWith(SummaryLabel, StringComparison.OrdinalIgnoreCase);
        var isPublicVersion = text.Contains(NonConfidentialLabel, StringComparison.OrdinalIgnoreCase);
        if (!isSummary && !isPublicVersion) return;

        foreach (var anchor in item.QuerySelectorAll("a[href]"))
        {
            var label = RegulatorPublicationMarkup.Compact(anchor.TextContent);
            if (label.Contains("no public version", StringComparison.OrdinalIgnoreCase)) continue;
            var type = DecisionType(label) ?? DecisionType(text);
            if (isSummary && JournalAddress(anchor) is { } journal)
            {
                entries.Add(new ArchiveEntry(number, title, date, journal, type, "official-journal-summary"));
                continue;
            }
            if (!isPublicVersion || RegulatorPublicationMarkup.SameHostAddress(DocumentOrigin, anchor, PublicDecisionPath()) is not { } document)
                continue;
            var pathNumber = PdfCaseNumber().Match(document.AbsolutePath).Groups[1].Value;
            if (pathNumber == number)
                entries.Add(new ArchiveEntry(number, title, date, document, type,
                    text.Contains("provisional", StringComparison.OrdinalIgnoreCase) ? "provisional-non-confidential" : "non-confidential"));
        }
    }

    private static IEnumerable<PublishedRecord> BuildRecords(IEnumerable<ArchiveEntry> group, DateTimeOffset retrievedAt)
    {
        var entries = group.ToArray();
        var summaries = entries.Where(entry => entry.IsSummary).DistinctBy(entry => entry.Link).ToArray();
        var usedSummaries = new HashSet<Uri>();
        foreach (var entry in entries.Where(entry => !entry.IsSummary).DistinctBy(entry => entry.Link))
        {
            var candidates = summaries.Where(summary => summary.Type == entry.Type || summary.Type is null || entry.Type is null).ToArray();
            var onSameDay = candidates.Where(summary => entry.Date is not null && summary.Date == entry.Date).ToArray();
            var related = onSameDay is [var sameDay] ? sameDay : null;
            if (related is not null) usedSummaries.Add(related.Link);
            yield return ToRecord(entry, related, related?.Date, retrievedAt);
        }
        foreach (var summary in summaries.Where(summary => !usedSummaries.Contains(summary.Link)))
            yield return ToRecord(summary, summary, summary.Date, retrievedAt);
    }

    private static PublishedRecord ToRecord(ArchiveEntry entry, ArchiveEntry? relatedSummary, DateOnly? decisionDate, DateTimeOffset retrievedAt)
    {
        var caseNumber = $"AT.{entry.CaseNumber}";
        var details = new Dictionary<string, string>
        {
            ["caseNumber"] = caseNumber,
            ["documentKind"] = entry.IsSummary ? "commission-decision-summary" : "commission-decision-public-version",
            ["publicationVersion"] = entry.Version,
            ["documentUrl"] = entry.Link.AbsoluteUri,
            ["archiveUrl"] = Index.AbsoluteUri,
            ["caseUrl"] = $"https://{OfficialBudgetHosts.EuCompetition}/cases/{caseNumber}"
        };
        if (entry.Type is not null) details["decisionType"] = entry.Type;
        if (entry.Date is not null) details["archiveEntryDate"] = EuDecisionSearchClient.Value(entry.Date);
        if (relatedSummary is not null) details["officialJournalSummaryUrl"] = relatedSummary.Link.AbsoluteUri;
        var id = $"{EuDecisionSearchClient.CompetitionSource}:{EuDecisionSearchClient.DocumentKey(entry.Link)}";
        var document = new SearchDocument(id, EuDecisionSearchClient.CompetitionSource, entry.Title, entry.Link.AbsoluteUri,
            Publisher, caseNumber, "", EuDecisionSearchClient.Value(decisionDate), retrievedAt, State: EuDecisionSearchClient.LinkedDocument)
        { Details = details };
        return new PublishedRecord(document, decisionDate);
    }

    private static bool Matches(string query, ArchiveEntry entry)
    {
        var match = CaseQuery().Match(query);
        return match.Success ? entry.CaseNumber == match.Groups[1].Value :
            SearchText.FoldTurkish(entry.Title).Contains(SearchText.FoldTurkish(query), StringComparison.Ordinal);
    }

    private static string? DecisionType(string text) =>
        text.Contains("settlement", StringComparison.OrdinalIgnoreCase) ? "settlement" :
        text.Contains("ordinary", StringComparison.OrdinalIgnoreCase) ? "ordinary" : null;

    private static Uri? JournalAddress(IElement anchor) =>
        Uri.TryCreate(anchor.GetAttribute("href"), UriKind.Absolute, out var address) &&
        address.Scheme == Uri.UriSchemeHttps && address.IdnHost == JournalHost && address.IsDefaultPort &&
        address.UserInfo.Length == 0 && address.Fragment.Length == 0 &&
        address.AbsolutePath == "/legal-content/EN/TXT/" && address.Query.StartsWith("?uri=", StringComparison.Ordinal)
            ? address : null;

    private sealed record ArchiveEntry(string CaseNumber, string Title, DateOnly? Date, Uri Link, string? Type, string Version)
    {
        internal bool IsSummary => Version == "official-journal-summary";
    }

    private sealed record PublishedRecord(SearchDocument Document, DateOnly? Date);

    [GeneratedRegex(@"^(?:AT[. ]*)?([0-9]{5})\s*[-–—]\s*(\S.*)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex CaseHeading();

    [GeneratedRegex(@"^(?:AT[. ]*)?([0-9]{5})$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex CaseQuery();

    [GeneratedRegex(@"^/competition/antitrust/(?:cases1/[0-9]+/AT_[0-9]{5}|cases/dec_docs/[0-9]+/[0-9]{5})_[0-9_]+\.pdf$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex PublicDecisionPath();

    [GeneratedRegex(@"(?:/|AT_)([0-9]{5})_[0-9_]+\.pdf$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex PdfCaseNumber();
}
