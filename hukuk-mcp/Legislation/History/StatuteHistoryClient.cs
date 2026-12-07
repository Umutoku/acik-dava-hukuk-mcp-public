using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class StatuteHistoryClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new StatuteHistoryClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All,
        AppliesEffectiveDate: true);

    private const int MaximumDocumentBytes = 4 * 1024 * 1024;

    internal static bool Supports(string source) => source is LegislativeSources.History or LegislativeSources.Chain;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var identifier = LawQuery.Parse(query);
        var hasDate = SearchRequest.TryDate(filters.EffectiveOn, out _);
        if (identifier.Number is null || identifier.Article is null || page != 1 ||
            hasDate != (source == LegislativeSources.History) ||
            filters with { EffectiveOn = null } != new SearchFilters())
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.InvalidHistory));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        var selection = HistoryCatalog.Select(request);
        using var originalRequest = new HttpRequestMessage(HttpMethod.Get, selection.OriginalTextUrl);
        var original = StatuteHistoryEvidence.ReadOriginal(
            await transport.Fetch(originalRequest, MaximumDocumentBytes, LegislativeSources.Html, token, authorize), selection, token);
        using var amendmentRequest = new HttpRequestMessage(HttpMethod.Get, selection.Provision.Amendment.TextUrl);
        var amendment = StatuteHistoryEvidence.ReadAmendment(
            await transport.FetchFollowing(originalRequest.RequestUri!, amendmentRequest, MaximumDocumentBytes,
                LegislativeSources.Html, token), selection.Provision, original.Passage, token);
        var gazette = selection.Chain
            ? await ConfirmPublication(selection.Provision.Amendment, originalRequest.RequestUri!, token)
            : default;
        return StatuteHistoryResult.Create(request, selection, original, amendment, gazette, clock);
    }

    private async Task<(string? Pdf, ResearchFailure? Failure)> ConfirmPublication(
        Enactment publication, Uri originalAddress, CancellationToken token)
    {
        var archive = new GazetteArchiveClient(transport, clock);
        var issue = int.Parse(publication.GazetteIssue, CultureInfo.InvariantCulture);
        var date = publication.PublishedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var lookup = new SearchRequest(GazetteArchiveClient.Source, date, 1, new(IssueNumber: issue));
        try
        {
            var confirmed = await archive.Search(lookup, null, token, originalAddress);
            return (confirmed.Documents.SingleOrDefault()?.Url ?? throw StatuteHistoryEvidence.Unverified(), null);
        }
        catch (ResearchFailure error)
        {
            return (null, error);
        }
    }
}
