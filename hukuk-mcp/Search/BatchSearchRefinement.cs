using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class BatchSearchRefinement
{
    private const string Ready = "ready";
    private const string Review = SearchBatchInput.NeedsReview;
    private const string MixedApproval = "mixed-approval";
    private const string ContinueFirst = "continue-first";
    private const string SourceDeferred = "source-deferred";
    private const string NoSafeAlternative = "no-safe-alternative";
    private const string NotNeeded = "not-needed";
    private const string NoResults = "no-results";
    private const string FilteredEmpty = "page-filter-empty";
    private const string NoTopicEvidence = "no-topic-evidence";

    internal static Plan Build(IEnumerable<Outcome> outcomes, OfficialSourceGuidance guidance,
        Func<SearchRequest, bool> hasApproval)
    {
        var candidates = new List<Candidate>();
        var ready = new List<SearchRequest>();
        var review = new List<SearchRequest>();
        var paginationPending = false;
        var sourceDeferred = false;
        var exhausted = false;
        foreach (var outcome in outcomes)
        {
            var reason = outcome.Status;
            if (outcome.Documents.Count > 0)
            {
                if (outcome.Status != "ok" || !SearchRelevanceRanking.NoTopicEvidence(outcome.Request, outcome.Documents))
                    continue;
                reason = NoTopicEvidence;
            }
            if (outcome.CanContinue || outcome.Status == Review)
            {
                paginationPending = true;
                continue;
            }
            if (outcome.HasMore || reason is not (NoResults or FilteredEmpty or NoTopicEvidence))
            {
                sourceDeferred = true;
                continue;
            }

            exhausted = true;
            var next = SearchExpansion.NextAutomatic(outcome.Request, guidance);
            if (next is null)
                continue;

            var approved = hasApproval(next);
            (approved ? ready : review).Add(next);
            candidates.Add(new(next.Source, reason, approved ? Ready : Review,
                SearchBatchInput.ToWire(outcome.Request), SearchBatchInput.ToWire(next)));
        }

        return new(Status(), candidates, ready, review);

        string Status()
        {
            if (ready.Count > 0)
                return review.Count == 0 ? Ready : MixedApproval;
            if (review.Count > 0)
                return Review;
            if (paginationPending)
                return ContinueFirst;
            if (exhausted)
                return NoSafeAlternative;
            return sourceDeferred ? SourceDeferred : NotNeeded;
        }
    }

    internal sealed record Outcome(SearchRequest Request, string Status, IReadOnlyList<SourceObservation> Documents,
        bool HasMore, bool CanContinue);
    internal sealed record Candidate(string Source, string Reason, string Status, JsonElement Before, JsonElement After);

    internal sealed record Plan(string Status, IReadOnlyList<Candidate> Candidates, IReadOnlyList<SearchRequest> ReadySearches,
        IReadOnlyList<SearchRequest> ReviewSearches)
    {
        internal object ToWire(object? executed)
        {
            var arguments = executed is not null || ReadySearches.Count == 0 ? null : SearchBatchInput.ToBatchWire(ReadySearches, 1);
            var approvalArguments = ReviewSearches.Count == 0 ? null : SearchBatchInput.ToBatchWire(ReviewSearches, 1);
            string[] localApprovalArgs = approvalArguments is null ? [] :
                [ResearchMcpOptions.BatchApprovalFlag, JsonSerializer.Serialize(approvalArguments)];
            return new { Status, Candidates, arguments, approvalArguments, localApprovalArgs, executed };
        }
    }
}
