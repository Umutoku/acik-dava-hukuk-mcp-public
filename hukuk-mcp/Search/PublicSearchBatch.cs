using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed class PublicSearchBatch(PublicSearch? search, TimeProvider clock, OfficialSourceGuidance guidance)
{
    private const string Ok = "ok";
    private const string Failed = "failed";
    private const string Partial = "partial";
    private const string RepeatedPage = "repeated-page";

    internal async Task<object> Run(SearchBatchInput batch, CancellationToken cancellation)
    {
        var sources = await Execute(batch.Searches, batch.MaxPages, cancellation);
        var refinement = BatchSearchRefinement.Build(sources.Select(source => new BatchSearchRefinement.Outcome(
            source.LastRequest, source.Pages[^1].Status, source.Documents, source.Pages[^1].HasMore,
            source.Pages[^1].NextSearchArguments.HasValue)), guidance, request => search?.HasApproval(request) == true);
        BatchResponse? executed = null;
        if (batch.AutoRefine && refinement.ReadySearches.Count > 0)
        {
            // One round only. RunSource rechecks the exact approval before any provider request.
            var retries = await Execute(refinement.ReadySearches, 1, cancellation);
            executed = BuildResponse(retries, refinement.ReadySearches, 1, autoRefine: false);
        }
        return BuildResponse(sources, batch.Searches, batch.MaxPages, batch.AutoRefine, refinement.ToWire(executed));
    }

    private Task<SourceRun[]> Execute(IEnumerable<SearchRequest> requests, int maxPages, CancellationToken cancellation) =>
        Task.WhenAll(requests.Select(request => RunSource(request, maxPages, cancellation)));

    private static BatchResponse BuildResponse(SourceRun[] sources, IEnumerable<SearchRequest> requests, int maxPages,
        bool autoRefine, object? refinement = null)
    {
        var runs = sources.SelectMany(source => source.Pages).ToArray();
        var documents = sources.SelectMany(source => source.Documents).ToArray();
        var cards = SearchRelevanceRanking.Rank(SearchSourceCards.Build(documents), requests);
        var failed = sources.Count(source => source.Pages.All(page => page.IsError));
        var status = failed == sources.Length ? Failed : runs.Any(run => run.IsError || run.Status is Partial or RepeatedPage) ? Partial : Ok;
        return new(status, runs, cards, BuildContinuation(sources, maxPages, autoRefine),
            new(sources.Length, sources.Length - failed, failed, documents.Length, cards.Count, documents.Length - cards.Count),
            refinement);
    }

    private async Task<SourceRun> RunSource(SearchRequest request, int maxPages, CancellationToken cancellation)
    {
        var pages = new List<BatchSourceResult>();
        var documents = new List<SourceObservation>();
        string[] previousIds = [];
        if (guidance.IsManualSearch(request))
        {
            const string manual = OfficialSourceGuidance.ManualCode;
            var fallback = guidance.ForFailure(request.Source, manual, request.Query);
            return new([ErrorPage(request, manual, ResearchMessages.Get(ResearchMessages.PublicSourceBrowserOnly), fallback)], documents, request);
        }
        if (search is null)
            return new([ErrorPage(request, SearchBatchInput.NeedsReview, ResearchMessages.Get(ResearchMessages.PublicSearchApproval))],
                documents, request);

        for (var fetched = 0; fetched < maxPages; fetched++)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var result = await search.Run(request, cancellation, queueByHost: true);
                var currentIds = result.Filter is null ? result.Sources.Select(document => document.Id).ToArray() : [];
                if (currentIds.Length > 0 && currentIds.SequenceEqual(previousIds, StringComparer.Ordinal))
                {
                    pages.Add(new(request.Source, request.Page, RepeatedPage, ResearchMessages.Get(ResearchMessages.SearchRepeatedPage),
                        0, result.Total, result.HasMore, result.Cached, result.SearchScope, null, null));
                    break;
                }
                previousIds = currentIds;
                pages.Add(new(request.Source, request.Page, result.Status, result.Message, result.Sources.Count,
                    result.Total, result.HasMore, result.Cached, result.SearchScope, result.Filter, result.Article,
                    NextSearchArguments: result.NextSearchArguments,
                    CitationVerifyArguments: PublicCitationVerifier.StatuteArguments(request, result)));
                documents.AddRange(result.Sources.Select((document, index) =>
                    new SourceObservation(request.Source, document, result.Article, request.Page, index + 1)
                    {
                        ReadPassage = search.ReadPassage(document)
                    }));
                if (result.NextSearchArguments is null || fetched + 1 == maxPages)
                    break;
                request = request with { Page = request.Page + 1 };
            }
            catch (ResearchFailure error)
            {
                var fallback = guidance.ForFailure(request.Source, error.Code);
                pages.Add(ErrorPage(request, error.Code, error.Message, fallback, error.RetryAt,
                    OfficialSupportDraft.Create(fallback, SearchBatchInput.BatchTool, error, clock), error.FailureKind));
                break;
            }
        }
        return new(pages, documents, request);
    }

    private static object BuildContinuation(IEnumerable<SourceRun> sources, int maxPages, bool autoRefine)
    {
        var next = new List<JsonElement>();
        var approval = new List<JsonElement>();
        var deferred = new List<DeferredSource>();
        var exhausted = new List<string>();
        foreach (var source in sources)
        {
            var last = source.Pages[^1];
            if (last.NextSearchArguments is { } arguments)
                next.Add(arguments);
            else if (last.Status == SearchBatchInput.NeedsReview)
                approval.Add(SearchBatchInput.ToWire(source.LastRequest));
            else if (last.IsError || last.Status is Partial or RepeatedPage)
                deferred.Add(new(last.Source, last.Page, last.Status, last.RetryAt, last.FailureKind));
            else if (last.HasMore)
                deferred.Add(new(last.Source, last.Page, "page-limit", null));
            else
                exhausted.Add(last.Source);
        }
        return new
        {
            arguments = Arguments(next, maxPages),
            approvalArguments = Arguments(approval, 1),
            deferred,
            exhausted
        };

        object? Arguments(List<JsonElement> searches, int pages)
        {
            if (searches.Count == 0)
                return null;
            return autoRefine ? new { searches, maxPages = pages, autoRefine } : (object)new { searches, maxPages = pages };
        }
    }

    private static BatchSourceResult ErrorPage(SearchRequest request, string code, string message,
        OfficialBrowserGuidance? guidance = null, DateTimeOffset? retryAt = null, OfficialSupportDraft? issueDraft = null,
        string? failureKind = null) =>
        new(request.Source, request.Page, code, message, 0, null, false, false, null, null, null, true, retryAt, guidance, issueDraft,
            FailureKind: failureKind);

    private sealed record SourceRun(IReadOnlyList<BatchSourceResult> Pages, IReadOnlyList<SourceObservation> Documents,
        SearchRequest LastRequest);
    private sealed record BatchResponse(string Status, IReadOnlyList<BatchSourceResult> Runs, IReadOnlyList<SearchSourceCard> Cards,
        object Continuation, BatchCounts Counts,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? Refinement);
    private sealed record BatchCounts(int RequestedSources, int CompletedSources, int FailedSources, int ReturnedRecords,
        int UniqueRecords, int MergedRecords);

    private sealed record DeferredSource(string Source, int Page, string Status, DateTimeOffset? RetryAt,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? FailureKind = null);

    private sealed record BatchSourceResult(
        string Source, int Page, string Status, string Message, int Returned, int? UpstreamTotal, bool HasMore, bool Cached,
        string? SearchScope, SearchFilterSummary? Filter, StatuteArticle? Article, bool IsError = false, DateTimeOffset? RetryAt = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        OfficialBrowserGuidance? Guidance = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        OfficialSupportDraft? IssueDraft = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        JsonElement? NextSearchArguments = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        JsonElement? CitationVerifyArguments = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? FailureKind = null);
}
