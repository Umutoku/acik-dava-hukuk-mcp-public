using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class PublicSearch(OfficialSearchClient client, IEnumerable<SearchRequest> approved, TimeProvider clock,
    PublicCacheStore? publicCache = null)
{
    private readonly HashSet<SearchRequest> approvals = [.. approved];
    private readonly HashSet<SearchRequest> served = [];
    private readonly Dictionary<SearchCacheKey, (SearchPage Page, DateTimeOffset Expires)> cache = [];
    private readonly Dictionary<SearchCacheKey, Task<SearchPage>> requests = [];
    private readonly object gate = new();
    private readonly Dictionary<string, SearchDocument> exposedDecisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> exposedLawPdfs = new(StringComparer.Ordinal);

    internal SearchDocument? FindExposedDecision(string id)
    {
        lock (gate)
        {
            return exposedDecisions.GetValueOrDefault(id);
        }
    }

    internal async Task<PublicSearchResult> Run(SearchRequest request, CancellationToken cancellation)
    {
        Task<SearchPage> pending;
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
                pending = current;
                cached = false;
            }
            else
            {
                if (!hasApproval)
                {
                    throw new ResearchFailure("needs-review", "Bu kaynak, sorgu, sayfa ve filtre için yerel onay gerekli.");
                }

                // Register before the asynchronous operation can finish.
                var completion = new TaskCompletionSource<SearchPage>(TaskCreationOptions.RunContinuationsAsynchronously);
                var lawNumber = request.Filters.LawNumber ?? request.LawLocator?.Number;
                var knownPdf = lawNumber is null ? null : exposedLawPdfs.GetValueOrDefault(lawNumber);
                pending = completion.Task;
                requests.Add(key, pending);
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
                        }, cancellation, knownPdf);
                        lock (gate)
                        {
                            cache[key] = (result, clock.GetUtcNow() + TimeSpan.FromMinutes(10));
                        }
                        completion.SetResult(result);
                    }
                    catch (OperationCanceledException error)
                    {
                        completion.SetCanceled(error.CancellationToken);
                    }
                    catch (Exception error)
                    {
                        completion.SetException(error);
                    }
                    finally
                    {
                        lock (gate)
                        {
                            requests.Remove(key);
                        }
                    }
                }
            }
        }

        var result = Filter(request, await pending.WaitAsync(cancellation), cached);
        if (publicCache is not null && !result.Stale)
            await publicCache.Observe(result.Sources.Select(PublicCacheRecord.From), cancellation);
        return result;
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
        return new(status, message, selected, page.SearchScope, selected.Length > 0 ? page.Article : null, total,
            page.HasMore ?? (page.Total > request.Page * page.PageSize), cached,
            unique.FirstOrDefault()?.RetrievedAt ?? clock.GetUtcNow(),
            filterPage ? new("returned-page-only", filters, unique.Length, selected.Length, total) : null);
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
