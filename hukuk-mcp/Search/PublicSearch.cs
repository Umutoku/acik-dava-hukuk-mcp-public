using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class PublicSearch(OfficialSearchClient client, IEnumerable<SearchRequest> approved, TimeProvider clock,
    PublicCacheStore? publicCache = null)
{
    private readonly HashSet<SearchRequest> approvals = [.. approved];
    private readonly HashSet<SearchRequest> served = [];
    private readonly Dictionary<SearchCacheKey, (SearchPage Page, DateTimeOffset Expires)> cache = [];
    private readonly Dictionary<SearchCacheKey, PendingSearch> requests = [];
    private readonly object gate = new();
    private readonly Dictionary<string, SearchDocument> exposedDecisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (SearchDocument Card, string Passage)> readDecisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> exposedLawPdfs = new(StringComparer.Ordinal);

    internal SearchDocument? FindExposedDecision(string id)
    {
        lock (gate)
        {
            return exposedDecisions.GetValueOrDefault(id);
        }
    }

    internal void RecordRead(SearchDocument card, string text)
    {
        lock (gate)
            readDecisions[card.Id] = (card, text);
    }

    internal string? ReadPassage(SearchDocument card)
    {
        // Reuse only the same result snapshot. Never fetch a document for ranking.
        lock (gate)
        {
            if (!readDecisions.TryGetValue(card.Id, out var read)) return null;
            return read.Card == (card with { NextAction = read.Card.NextAction }) ? read.Passage : null;
        }
    }

    internal bool HasApproval(SearchRequest request)
    {
        var key = SearchCacheKey.From(request);
        lock (gate)
        {
            return approvals.Contains(request) || served.Contains(request) &&
                (requests.ContainsKey(key) || cache.TryGetValue(key, out var saved) && saved.Expires > clock.GetUtcNow());
        }
    }

    internal void Grant(IEnumerable<SearchRequest> requestsToApprove)
    {
        lock (gate)
        {
            approvals.UnionWith(requestsToApprove);
        }
    }

    internal async Task<PublicSearchResult> Run(SearchRequest request, CancellationToken cancellation, bool queueByHost = false)
    {
        cancellation.ThrowIfCancellationRequested();
        Task<SearchPage> pending;
        PendingSearch? shared = null;
        bool cached;
        var key = SearchCacheKey.From(request);
        lock (gate)
        {
            var hasApproval = approvals.Contains(request);
            var canReuse = hasApproval || served.Contains(request);
            if (canReuse && cache.TryGetValue(key, out var saved) && saved.Expires > clock.GetUtcNow())
            {
                pending = Task.FromResult(saved.Page);
                cached = true;
            }
            else if (canReuse && requests.TryGetValue(key, out var current))
            {
                shared = current;
                current.Waiters++;
                pending = current.Completion.Task;
                cached = false;
            }
            else
            {
                if (!hasApproval)
                {
                    throw new ResearchFailure(SearchBatchInput.NeedsReview, ResearchMessages.Get(ResearchMessages.PublicSearchApproval));
                }

                // Keep the provider request alive while any approved caller is still waiting.
                var state = new PendingSearch();
                shared = state;
                var lawNumber = request.Filters.LawNumber ?? request.LawLocator?.Number;
                var knownPdf = lawNumber is null ? null : exposedLawPdfs.GetValueOrDefault(lawNumber);
                pending = state.Completion.Task;
                requests.Add(key, state);
                _ = Fetch();
                cached = false;

                async Task Fetch()
                {
                    try
                    {
                        var result = await client.Search(request, () =>
                        {
                            lock (gate)
                            {
                                approvals.Remove(request);
                                served.Add(request);
                            }
                        }, state.Stop.Token, knownPdf, queueByHost);
                        lock (gate)
                        {
                            if (state.Cancellation is null)
                                cache[key] = (result, clock.GetUtcNow() + TimeSpan.FromMinutes(10));
                        }
                        state.Completion.SetResult(result);
                    }
                    catch (OperationCanceledException error)
                    {
                        state.Completion.SetCanceled(error.CancellationToken);
                    }
                    catch (Exception error)
                    {
                        if (state.Stop.IsCancellationRequested)
                            state.Completion.SetCanceled(state.Stop.Token);
                        else
                            state.Completion.SetException(error);
                    }
                    finally
                    {
                        Task? cancellationCallbacks;
                        lock (gate)
                        {
                            RemovePending(key, state);
                            cancellationCallbacks = state.Cancellation;
                        }
                        if (cancellationCallbacks is not null)
                            await cancellationCallbacks.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                        state.Stop.Dispose();
                    }
                }
            }
        }

        SearchPage page;
        try
        {
            page = await pending.WaitAsync(cancellation);
        }
        finally
        {
            if (shared is not null)
                ReleaseWaiter(key, shared);
        }
        var result = Filter(request, page, cached);
        if (publicCache is not null && !result.Stale)
            await publicCache.Observe(result.Sources.Select(PublicCacheRecord.From), cancellation);
        return result;
    }

    private void ReleaseWaiter(SearchCacheKey key, PendingSearch state)
    {
        lock (gate)
        {
            if (--state.Waiters == 0 && !state.Completion.Task.IsCompleted)
            {
                RemovePending(key, state);
                state.Cancellation = state.Stop.CancelAsync();
            }
        }
    }

    private void RemovePending(SearchCacheKey key, PendingSearch state)
    {
        if (requests.TryGetValue(key, out var current) && current == state)
            requests.Remove(key);
    }

    private sealed class PendingSearch
    {
        internal CancellationTokenSource Stop { get; } = new();
        internal TaskCompletionSource<SearchPage> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Waiters { get; set; } = 1;
        internal Task? Cancellation { get; set; }
    }

    private PublicSearchResult Filter(SearchRequest request, SearchPage page, bool cached)
    {
        var filters = request.Filters;
        var unique = page.Documents.DistinctBy(document => document.Id).ToArray();
        var sourceAppliedFilters = SearchSources.Find(request.Source)?.AppliesEffectiveDate == true;
        var dated = !sourceAppliedFilters && !string.IsNullOrEmpty(filters.EffectiveOn);
        var filterPage = !sourceAppliedFilters && filters.Active;
        var selected = filterPage ? unique.Where(document => Matches(document, filters)).ToArray() : unique;
        var missingArticle = page.SearchScope == "official-pdf-article" && page.Total == 0;
        lock (gate)
        {
            foreach (var decision in selected.Where(document => DecisionReadRequest.ValidId(document.Id)))
            {
                exposedDecisions[decision.Id] = decision;
            }

            if (page.SearchScope is "official-law-title" or "official-law-content")
            {
                foreach (var law in selected)
                {
                    exposedLawPdfs[law.EsasNo] = law.Url;
                }
            }
        }
        var status = dated ? "effective-date-unverified" :
            missingArticle ? "article-not-found" :
            page.IncompleteReason is not null ? "partial" :
            selected.Length > 0 ? "ok" : filterPage ? "page-filter-empty" : "no-results";

        var message = dated ? "Bu kanun sürümü için geçmiş yürürlük tarihi doğrulanamadı." :
            missingArticle ? "İstenen madde, resmî PDF’nin çıkarılan metninde bulunamadı." :
            page.IncompleteReason ?? (filterPage
                ? string.Format(CultureInfo.CurrentUICulture, ResearchMessages.Get(ResearchMessages.ReturnedPageMatches),
                    unique.Length, selected.Length)
                : $"{selected.Length} resmî künye.");
        int? total = page.TotalKnown ? page.Total : null;
        var hasMore = page.HasMore ?? (page.Total > request.Page * page.PageSize);
        var sources = selected.Select(document => document.NextAction is null && DecisionReadRequest.ValidId(document.Id)
            ? document with { NextAction = ResearchToolHandoff.ForDecision(document.Id) }
            : document).ToArray();
        return new(status, message, sources, page.SearchScope, selected.Length > 0 ? page.Article : null, total,
            hasMore, cached,
            unique.FirstOrDefault()?.RetrievedAt ?? clock.GetUtcNow(),
            filterPage ? new("returned-page-only", filters, unique.Length, selected.Length, total) : null)
        {
            NextSearchArguments = hasMore ? SearchBatchInput.NextPageArguments(request) : null
        };
    }

    private static bool Matches(SearchDocument document, SearchFilters filters)
    {
        var kind = document.Source == "kanun" ? "statute" : "decision";
        if (!string.IsNullOrEmpty(filters.EffectiveOn) ||
            !string.IsNullOrEmpty(filters.Kind) && filters.Kind != kind ||
            !string.IsNullOrEmpty(filters.Language) && filters.Language != "TUR" ||
            !string.IsNullOrEmpty(filters.Court) && !MatchesCourt(document.Court, filters.Court) ||
            !string.IsNullOrEmpty(filters.EsasNo) && filters.EsasNo != document.EsasNo ||
            !string.IsNullOrEmpty(filters.KararNo) && filters.KararNo != document.KararNo)
        {
            return false;
        }

        var fromSet = SearchRequest.TryDate(filters.From, out var from);
        var toSet = SearchRequest.TryDate(filters.To, out var to);
        if (!fromSet && !toSet)
        {
            return true;
        }

        return DateOnly.TryParseExact(document.DecisionDate, ["yyyy-MM-dd", "d.M.yyyy", "dd.MM.yyyy", "d/M/yyyy", "dd/MM/yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) &&
            (!fromSet || day >= from) && (!toSet || day <= to);
    }

    private static bool MatchesCourt(string value, string filter)
    {
        var phrase = Regex.Escape(SearchText.FoldTurkish(filter));
        return phrase.Length > 0 && Regex.IsMatch(SearchText.FoldTurkish(value), @"(?<![\p{L}\d])" + phrase + @"(?![\p{L}\d])",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }

}
