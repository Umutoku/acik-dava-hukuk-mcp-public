namespace AcikDava.HukukMcp;

internal sealed class PublicSearchBatch(PublicSearch? search, TimeProvider clock, OfficialSourceGuidance guidance)
{
    private const string Ok = "ok";
    private const string Failed = "failed";
    private const string Partial = "partial";

    internal async Task<object> Run(SearchBatchInput batch, CancellationToken cancellation)
    {
        var runs = new List<BatchSourceResult>();
        var documents = new List<SourceObservation>();
        foreach (var request in batch.Searches)
        {
            cancellation.ThrowIfCancellationRequested();
            if (guidance.IsManualSearch(request))
            {
                const string manual = OfficialSourceGuidance.ManualCode;
                runs.Add(new(request.Source, request.Page, manual, ResearchMessages.Get(ResearchMessages.PublicSourceBrowserOnly),
                    0, null, false, false, null, null, null, true, Guidance: guidance.ForFailure(request.Source, manual, request.Query)));
                continue;
            }
            if (search is null)
            {
                runs.Add(new(request.Source, request.Page, SearchBatchInput.NeedsReview, ResearchMessages.Get(ResearchMessages.PublicSearchApproval),
                    0, null, false, false, null, null, null, true));
                continue;
            }
            try
            {
                var result = await RequestBudget.RunAfterSpacing(() => search.Run(request, cancellation), clock, cancellation);
                runs.Add(new(request.Source, request.Page, result.Status, result.Message, result.Sources.Count,
                    result.Total, result.HasMore, result.Cached, result.SearchScope, result.Filter, result.Article));
                documents.AddRange(result.Sources.Select(document => new SourceObservation(request.Source, document)));
            }
            catch (ResearchFailure error)
            {
                var fallback = guidance.ForFailure(request.Source, error.Code);
                runs.Add(new(request.Source, request.Page, error.Code, error.Message, 0, null, false, false,
                    null, null, null, true, error.RetryAt, fallback,
                    OfficialSupportDraft.Create(fallback, SearchBatchInput.BatchTool, error, clock)));
            }
        }
        var cards = SearchSourceCards.Build(documents);
        var failed = runs.Count(run => run.IsError);
        return new
        {
            status = failed == runs.Count ? Failed : failed > 0 || runs.Any(run => run.Status == Partial) ? Partial : Ok,
            runs,
            cards,
            counts = new
            {
                requestedSources = runs.Count,
                completedSources = runs.Count - failed,
                failedSources = failed,
                returnedRecords = documents.Count,
                uniqueRecords = cards.Count,
                mergedRecords = documents.Count - cards.Count
            }
        };
    }

    private sealed record BatchSourceResult(
        string Source, int Page, string Status, string Message, int Returned, int? UpstreamTotal, bool HasMore, bool Cached,
        string? SearchScope, SearchFilterSummary? Filter, StatuteArticle? Article, bool IsError = false, DateTimeOffset? RetryAt = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        OfficialBrowserGuidance? Guidance = null,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        OfficialSupportDraft? IssueDraft = null);
}
