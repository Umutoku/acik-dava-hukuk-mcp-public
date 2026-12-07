using static AcikDava.HukukMcp.BoardDecisionRoutes;

namespace AcikDava.HukukMcp;

internal sealed class BoardDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new BoardDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    private const int LocalPageSize = 10;
    private const int DirectoryLimit = 2 * 1024 * 1024;
    private const int DocumentLimit = 12 * 1024 * 1024;
    private const int TitleLimit = 512;
    private const string Html = "text/html";
    private const string DirectoryProof = "official-index-metadata";
    private const string VerifiedProof = "official-document-verified";
    private const string LinkedProof = "official-index-linked-document";
    private const string DocumentExcerpt = "official-document-excerpt";
    private const string Partial = "partial";

    internal static bool Supports(string source) => source is Hsk or Ethics or Rtuk;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var selector = BoardDecisionQuery.Parse(source, query) ??
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.BoardDecisionQuery));
        if (filters with { From = null, To = null } != new SearchFilters() ||
            (selector.Series != RtukDecision && BoardDecisionQuery.HasDates(filters)) ||
            (page != 1 && selector.UsesPortalForm(filters)))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.BoardDecisionFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        var selector = BoardDecisionQuery.Parse(request.Source, request.Query)!;
        var series = selector.Series;
        var usesPortalPage = series == RtukDecision;
        var index = Index(series, usesPortalPage ? request.Page : 1);
        using var lookup = selector.Request(index, request.Filters);
        var bytes = await transport.Fetch(lookup, DirectoryLimit, Html, token, authorize);
        var directory = request.Source switch
        {
            Hsk => BoardJudicialDecisionIndex.Read(bytes, index, series),
            Ethics => BoardPublicEthicsIndex.Read(bytes, index, series),
            _ => BoardBroadcastDecisionIndex.Read(bytes, index, series)
        };
        var matches = directory.Entries.Where(entry => selector.Matches(entry) &&
            BoardDecisionQuery.MatchesDate(entry.Date, request.Filters)).ToArray();
        if (selector.Exact && series != RtukPrinciple && matches.Length > 1)
            throw Unverified();

        var rows = usesPortalPage ? matches : matches.Skip((request.Page - 1) * LocalPageSize).Take(LocalPageSize).ToArray();
        var hasMore = usesPortalPage ? directory.HasMore && !selector.UsesPortalForm(request.Filters) :
            request.Page * LocalPageSize < matches.Length;
        var pageSize = usesPortalPage ? Math.Max(1, directory.Entries.Count) : LocalPageSize;
        var result = new SearchPage(rows.Select(row => Record(request.Source, series, row, index)).ToArray(), matches.Length, pageSize,
            SearchScope: series, TotalKnown: !directory.HasMore && !directory.Incomplete, HasMore: hasMore,
            IncompleteReason: directory.Incomplete ? ResearchMessages.Get(ResearchMessages.BoardDecisionPartial) : null);
        if (!selector.Exact || matches.Length != 1 || rows is not [var selected])
            return result;

        using var document = new HttpRequestMessage(HttpMethod.Get, selected.Document);
        var expectedMedia = request.Source == Rtuk ? Html : BoardDecisionEvidence.Pdf;
        var payload = await transport.FetchFollowing(index, document, DocumentLimit, expectedMedia, token);
        var evidence = BoardDecisionEvidence.Read(series, selected, payload, token);
        return result with
        {
            Documents = [Record(request.Source, series, selected, index, evidence)],
            IncompleteReason = evidence.DocumentVerified ? null : ResearchMessages.Get(ResearchMessages.BoardDecisionPartial)
        };
    }

    private SearchDocument Record(string source, string series, BoardDecisionEntry entry, Uri index, BoardDecisionEvidence? evidence = null)
    {
        var date = evidence is { Date.Length: > 0 } ? evidence.Date : entry.Date;
        var number = evidence is { Number.Length: > 0 } ? evidence.Number : entry.Number;
        var meeting = evidence is { Meeting.Length: > 0 } ? evidence.Meeting : entry.Meeting;
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = series,
            ["indexUrl"] = index.AbsoluteUri,
            ["proof"] = evidence is null ? DirectoryProof : evidence.DocumentVerified ? VerifiedProof : LinkedProof
        };
        if (meeting.Length > 0)
            details["meetingNumber"] = meeting;
        if (entry.ArchiveLabel.Length > 0)
            details["archiveLabel"] = entry.ArchiveLabel;
        if (entry.ArchiveCategory.Length > 0)
            details["archiveCategory"] = entry.ArchiveCategory;
        if (evidence?.Limitation is { } limitation)
            details["publicationLimitation"] = limitation;
        if (evidence?.Year is { } year)
            details["decisionYear"] = year;

        var title = entry.Title.Length > TitleLimit ? entry.Title[..TitleLimit] : entry.Title;
        if (char.IsHighSurrogate(title[^1]))
            title = title[..^1];
        var text = evidence?.Excerpt ?? "";
        var state = evidence is { DocumentVerified: false } ? Partial : text.Length > 0 ? DocumentExcerpt : "metadata";
        return new SearchDocument($"{source}:{series}:{entry.Key}", source, title, entry.Document.AbsoluteUri,
            "", "", number, date, clock.GetUtcNow(), evidence?.Sha256 ?? "", text, state) { Details = details };
    }

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.BoardDecisionResponse));

    internal static ResearchFailure Unverified() => new("identity-unverified", ResearchMessages.Get(ResearchMessages.BoardDecisionIdentity));
}
