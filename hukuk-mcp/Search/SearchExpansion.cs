using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class SearchExpansion
{
    private const string PreviewStatus = "preview";
    private const string UserTopic = "requested-topic";
    private const string Variant = "alternative-search-term";
    private static readonly string[][] RelatedTerms =
    [
        ["kira tespit davası", "kira bedelinin tespiti", "kira bedeli tespiti"],
        ["kira uyarlama davası", "kira bedelinin uyarlanması"],
        ["kıdem tazminatı", "kıdem tazminatı alacağı"],
        ["bireysel başvuru", "bireysel başvuru kararı"],
        ["işe iade", "feshin geçersizliği ve işe iade"],
        ["konaklama hizmeti", "konaklama hizmeti alımı"]
    ];
    private static readonly string[] GenericEndings =
        ["hakkında karar", "hakkında", "davası", "kararları", "kararı", "emsalleri", "uygulaması", "mevzuatı"];

    internal static object Preview(SearchBatchInput input, OfficialSourceGuidance? guidance)
    {
        var requested = (input.Topics ?? []).Concat(input.Focus is null ? [] : [input.Focus])
            .DistinctBy(SearchText.FoldTurkish).ToArray();
        var alternatives = input.Searches.Select(request => Alternatives(request, requested, guidance)).ToArray();
        var changes = alternatives.SelectMany(items => items).ToArray();
        var rounds = Enumerable.Range(0, alternatives.Max(items => items.Length))
            .Select(index => alternatives.Where(items => items.Length > index).Select(items => items[index].After).ToArray())
            .ToArray();
        var approvals = rounds.Prepend(input.Searches)
            .Select(round => round.Where(request => IsLiveSearch(request, guidance)).ToArray())
            .Where(round => round.Length > 0)
            .SelectMany(round => new[]
            {
                ResearchMcpOptions.BatchApprovalFlag, JsonSerializer.Serialize(SearchBatchInput.ToBatchWire(round, input.MaxPages))
            }).ToArray();
        return new
        {
            status = PreviewStatus,
            networkRequested = false,
            message = ResearchMessages.Get(ResearchMessages.SearchExpansionPreview),
            changes = changes.Select(change => new
            {
                before = SearchBatchInput.ToWire(change.Before),
                after = SearchBatchInput.ToWire(change.After),
                changed = true,
                change.Reason
            }),
            arguments = SearchBatchInput.ToBatchWire(input.Searches, input.MaxPages),
            rounds = rounds.Select((round, index) => new
            {
                number = index + 1,
                arguments = SearchBatchInput.ToBatchWire(round, input.MaxPages)
            }),
            preservedSources = input.Searches.Where((_, index) => alternatives[index].Length == 0).Select(request => request.Source),
            localApprovalArgs = approvals
        };
    }

    private static ExpansionChange[] Alternatives(SearchRequest request, string[] requested, OfficialSourceGuidance? guidance)
    {
        if (!IsLiveSearch(request, guidance) || request.Filters.EsasNo is not null || request.Filters.KararNo is not null)
            return [];

        var (terms, reason) = requested.Length > 0 ? (requested, UserTopic) : (AutomaticTerms(request.Query), Variant);
        var output = new List<ExpansionChange>();
        var seen = new HashSet<SearchRequest> { request };
        foreach (var term in terms)
        {
            if (SearchText.FoldTurkish(term) == SearchText.FoldTurkish(request.Query))
                continue;
            try
            {
                var alternative = SearchRefinement.Refine(request, term, SearchBatchInput.ReplaceMode);
                if (alternative == request)
                    continue;
                alternative = alternative with { Page = 1 };
                SearchRequest.Parse(SearchBatchInput.ToWire(alternative));
                if (seen.Add(alternative))
                    output.Add(new(request, alternative, reason));
            }
            catch (ResearchFailure)
            {
                // Source-specific validation can reject an alternate without invalidating the other sources.
            }
        }
        return output.ToArray();
    }

    private static string[] AutomaticTerms(string query)
    {
        var parts = query.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
            return parts.Where(SearchRequest.IsPublicQuery).DistinctBy(SearchText.FoldTurkish)
                .Take(SearchBatchInput.MaximumTopics).ToArray();

        var folded = SearchText.FoldTurkish(query);
        return RelatedTerms.FirstOrDefault(group => group.Any(term => SearchText.FoldTurkish(term) == folded)) ?? [];
    }

    internal static SearchRequest? NextAutomatic(SearchRequest request, OfficialSourceGuidance guidance)
    {
        var filters = request.Filters;
        if (!IsLiveSearch(request, guidance) || request.Query.Any(char.IsDigit) || request.LawLocator?.Number is not null ||
            filters.EsasNo is not null || filters.KararNo is not null || filters.Ikn is not null ||
            filters.IssueNumber is not null || filters.LawNumber is not null)
            return null;

        var term = NextTerm(request.Query);
        if (term is null || !SearchRequest.IsPublicQuery(term))
            return null;
        try
        {
            // Keep every user filter and revalidate against this exact provider before emitting a new scope.
            return SearchRequest.Parse(SearchBatchInput.ToWire(request with { Query = term, Page = 1 }));
        }
        catch (ResearchFailure)
        {
            return null;
        }
    }

    private static string? NextTerm(string query)
    {
        var parts = query.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
            return parts.FirstOrDefault(part => part.Any(char.IsLetter) && SearchRequest.IsPublicQuery(part));

        var folded = SearchText.FoldTurkish(query);
        foreach (var group in RelatedTerms)
        {
            var index = Array.FindIndex(group, term => SearchText.FoldTurkish(term) == folded);
            if (index >= 0)
                return index + 1 < group.Length ? group[index + 1] : null;
        }

        var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        foreach (var ending in GenericEndings)
        {
            var length = ending.Contains(' ') ? 2 : 1;
            if (words.Length < length + 2 ||
                SearchText.FoldTurkish(string.Join(' ', words[^length..])) != SearchText.FoldTurkish(ending))
                continue;
            // Require an actual multiword topic after dropping a generic document label.
            var topic = words[..^length];
            return topic.Count(word => word.Any(char.IsLetter)) >= 2 ? string.Join(' ', topic) : null;
        }
        return null;
    }

    private static bool IsLiveSearch(SearchRequest request, OfficialSourceGuidance? guidance) =>
        guidance?.IsManualSearch(request) != true && SearchSources.Find(request.Source)?.Execute is not null;

    private sealed record ExpansionChange(SearchRequest Before, SearchRequest After, string Reason);
}
