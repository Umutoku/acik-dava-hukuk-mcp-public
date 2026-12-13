using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record SourceObservation(string RequestedSource, SearchDocument Document,
    [property: JsonIgnore] StatuteArticle? Article = null,
    int PublisherPage = 1, int PublisherRank = 1)
{
    internal string? ReadPassage { get; init; }
}
internal sealed record SearchSourceCard(SearchDocument Document, IReadOnlyList<SourceObservation> Evidence,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SearchRelevance? Relevance = null);

internal static partial class SearchSourceCards
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d.M.yyyy", "dd.MM.yyyy", "d/M/yyyy", "dd/MM/yyyy"];

    internal static IReadOnlyList<SearchSourceCard> Build(IEnumerable<SourceObservation> observations)
    {
        var groups = new List<List<IndexedObservation>>();
        var bySourceId = new Dictionary<(string Source, string Id), HashSet<List<IndexedObservation>>>();
        var byCitation = new Dictionary<DecisionCitation, HashSet<List<IndexedObservation>>>();
        foreach (var item in observations)
        {
            var indexed = new IndexedObservation(item, Citation(item.Document));
            var sourceId = (item.Document.Source, item.Document.Id);
            IEnumerable<List<IndexedObservation>> candidates = bySourceId.GetValueOrDefault(sourceId) ?? [];
            if (indexed.Citation is { } citation && byCitation.TryGetValue(citation, out var sameCitation))
                candidates = candidates.Concat(sameCitation).Distinct();

            var group = UniqueMatch(candidates, indexed);
            if (group is null)
            {
                group = [];
                groups.Add(group);
            }
            group.Add(indexed);
            Register(bySourceId, sourceId, group);
            if (indexed.Citation is { } fullCitation)
                Register(byCitation, fullCitation, group);
        }
        return groups.Select(CreateCard).ToArray();
    }

    private static List<IndexedObservation>? UniqueMatch(IEnumerable<List<IndexedObservation>> candidates, IndexedObservation observation)
    {
        List<IndexedObservation>? match = null;
        foreach (var candidate in candidates)
        {
            if (!candidate.All(member => Equivalent(member, observation)))
                continue;
            // Incomplete evidence may match multiple conflicting groups.
            if (match is not null)
                return null;
            match = candidate;
        }
        return match;
    }

    private static void Register<TKey>(Dictionary<TKey, HashSet<List<IndexedObservation>>> index,
        TKey key, List<IndexedObservation> group) where TKey : notnull
    {
        if (!index.TryGetValue(key, out var matches))
        {
            matches = [];
            index.Add(key, matches);
        }
        matches.Add(group);
    }

    private static SearchSourceCard CreateCard(List<IndexedObservation> group)
    {
        var evidence = group.Select(item => item.Observation).ToArray();
        var preferred = evidence.FirstOrDefault(item => DecisionReadRequest.IsBedestenId(item.Document.Id));
        return new((preferred ?? evidence[0]).Document, evidence);
    }

    private static bool Equivalent(IndexedObservation left, IndexedObservation right)
    {
        var first = left.Observation.Document;
        var second = right.Observation.Document;
        if (first.Sha256.Length > 0 && second.Sha256.Length > 0 &&
            !first.Sha256.Equals(second.Sha256, StringComparison.OrdinalIgnoreCase))
            return false;
        if (first.Source == second.Source && first.Id == second.Id)
            return left.Citation is null || right.Citation is null || left.Citation == right.Citation;
        return left.Citation is not null && left.Citation == right.Citation;
    }

    private static DecisionCitation? Citation(SearchDocument document)
    {
        var family = document.Source switch
        {
            "yargitay" or "yargitay-portal" => "yargitay",
            "danistay" or "danistay-portal" => "danistay",
            _ => null
        };
        if (family is null || !CourtPortalSearchClient.IsCitation(document.EsasNo) ||
            !CourtPortalSearchClient.IsCitation(document.KararNo) ||
            !TryDecisionDate(document.DecisionDate, out var date))
            return null;
        var court = CourtPunctuation().Replace(SearchText.FoldTurkish(document.Court), " ").Trim();
        if (court.StartsWith(family + " ", StringComparison.Ordinal))
            court = court[(family.Length + 1)..];
        return court.Length == 0 || court == family ? null : new(family, court, document.EsasNo, document.KararNo, date);
    }

    private sealed record DecisionCitation(string Family, string Court, string Docket, string Decision, DateOnly Date);
    private sealed record IndexedObservation(SourceObservation Observation, DecisionCitation? Citation);

    internal static bool TryDecisionDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date) &&
        SearchRequest.IsSupportedDate(date);

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex CourtPunctuation();
}
