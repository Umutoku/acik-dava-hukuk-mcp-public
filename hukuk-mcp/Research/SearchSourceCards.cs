using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record SourceObservation(string RequestedSource, SearchDocument Document);
internal sealed record SearchSourceCard(SearchDocument Document, IReadOnlyList<SourceObservation> Evidence);

internal static partial class SearchSourceCards
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "d.M.yyyy", "dd.MM.yyyy", "d/M/yyyy", "dd/MM/yyyy"];

    internal static IReadOnlyList<SearchSourceCard> Build(IEnumerable<SourceObservation> observations)
    {
        var groups = new List<List<SourceObservation>>();
        foreach (var item in observations)
        {
            // A record with missing evidence must not join two groups with conflicting evidence.
            var matching = groups.Where(group => group.All(member => Equivalent(member.Document, item.Document))).Take(2).ToArray();
            if (matching.Length == 1)
                matching[0].Add(item);
            else
                groups.Add([item]);
        }
        return groups.Select(group => new SearchSourceCard(
            group.Select(item => item.Document).FirstOrDefault(document => DecisionReadRequest.IsBedestenId(document.Id)) ?? group[0].Document,
            group)).ToArray();
    }

    private static bool Equivalent(SearchDocument first, SearchDocument second)
    {
        if (first.Sha256.Length > 0 && second.Sha256.Length > 0 &&
            !first.Sha256.Equals(second.Sha256, StringComparison.OrdinalIgnoreCase))
            return false;
        var firstCitation = Citation(first);
        var secondCitation = Citation(second);
        if (first.Source == second.Source && first.Id == second.Id)
            return firstCitation is null || secondCitation is null || firstCitation == secondCitation;
        return firstCitation is not null && firstCitation == secondCitation;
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

    internal static bool TryDecisionDate(string value, out DateOnly date) =>
        DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex CourtPunctuation();
}
