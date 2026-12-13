using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record SearchRelevance(int Score, string Level, string Basis, string MatchedSource,
    IReadOnlyList<string> Signals);

internal static partial class SearchRelevanceRanking
{
    private const string InvalidDecisionDate = "invalid-decision-date";
    private const int PassageLimit = 20_000;
    private const int IdentifierScore = 1_000;
    private const int TitlePhraseScore = 80;
    private const int PassagePhraseScore = 40;
    private const int TitleTermsScore = 40;
    private const int PassageTermsScore = 20;
    private const int ChamberScore = 6;
    private const int DateScore = 4;

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "bir", "bu", "da", "de", "icin", "ile", "mi", "mu", "ve", "veya"
    };

    internal static IReadOnlyList<SearchSourceCard> Rank(IReadOnlyList<SearchSourceCard> cards, IEnumerable<SearchRequest> requests)
    {
        var queries = requests.ToDictionary(request => request.Source, request => new RankQuery(request), StringComparer.Ordinal);
        return cards
            .Select(card => card with
            {
                Relevance = card.Evidence.Select(item => Evaluate(item, queries[item.RequestedSource]))
                    .MaxBy(relevance => relevance.Score)
            })
            .OrderByDescending(card => card.Relevance!.Score)
            .ThenBy(card => card.Relevance!.Signals.Contains(InvalidDecisionDate))
            .ToArray();
    }

    internal static bool NoTopicEvidence(SearchRequest request, IReadOnlyList<SourceObservation> documents)
    {
        // Unknown, partial and truncated texts do not establish a failed topic search.
        if (documents.Count == 0 || documents.Any(item => item.ReadPassage is not { Length: > 0 and <= PassageLimit }))
            return false;
        var query = new RankQuery(request);
        return query.Terms.Count > 0 && documents.All(item =>
            Evaluate(item, query).Level is "publisher-order" or "filters");
    }

    private static SearchRelevance Evaluate(SourceObservation item, RankQuery query)
    {
        var document = item.Document;
        var filters = query.Request.Filters;
        var court = !string.IsNullOrEmpty(filters.Court) && ContainsPhrase(Words(document.Court), query.Court);
        var date = query.MatchesDate(document.DecisionDate);
        var exact = MatchesIdentifier(item, query, court, date);
        var title = Match(document.Title, query);
        var passage = Match(TakePassage(item.Article?.Text ?? item.ReadPassage ?? document.Text), query,
            allowSuffixes: item.ReadPassage is not null);
        var invalidDate = DecisionReadRequest.ValidId(document.Id) && document.DecisionDate.Length > 0 &&
            !SearchSourceCards.TryDecisionDate(document.DecisionDate, out _);

        var signals = new List<string>();
        if (invalidDate) signals.Add(InvalidDecisionDate);
        if (item.ReadPassage is not null) signals.Add("session-read");
        if (passage.Inflected) signals.Add("inflected-terms");
        if (exact) signals.Add("identifier-match");
        if (title.Phrase) signals.Add("title-phrase");
        if (passage.Phrase) signals.Add("passage-phrase");
        if (!title.Phrase && title.Terms != 0) signals.Add("title-terms");
        if (!passage.Phrase && passage.Terms != 0) signals.Add("passage-terms");
        if (court) signals.Add("court-filter");
        if (date) signals.Add("date-filter");

        var total = Math.Max(query.Terms.Count, 1);
        var score = (exact ? IdentifierScore : 0) + (title.Phrase ? TitlePhraseScore : 0) +
                    (passage.Phrase ? PassagePhraseScore : 0) + TitleTermsScore * title.Terms / total +
                    PassageTermsScore * passage.Terms / total + (court ? ChamberScore : 0) + (date ? DateScore : 0);
        var level = exact ? "exact-identifier" : title.Phrase || passage.Phrase ? "phrase" :
            title.Terms + passage.Terms > 0 ? "terms" : court || date ? "filters" : "publisher-order";
        var basis = passage.Phrase || passage.Terms > 0 ? "passage" : "metadata";
        return new(score, level, basis, item.RequestedSource, signals);
    }

    private static bool MatchesIdentifier(SourceObservation item, RankQuery query, bool court, bool date)
    {
        var document = item.Document;
        var filters = query.Request.Filters;
        if (!string.IsNullOrEmpty(filters.Court) && !court || query.HasDateFilter && !date)
            return false;
        if (!string.IsNullOrEmpty(filters.EsasNo) || !string.IsNullOrEmpty(filters.KararNo))
            return MatchesOptional(filters.EsasNo, document.EsasNo) && MatchesOptional(filters.KararNo, document.KararNo);
        if (query.Law is { Number: { } law, Article: { } article })
            return Equal(law, document.EsasNo) && Equal(article, item.Article?.Address ?? document.Details?.GetValueOrDefault("article"));

        var identifier = filters.Ikn ?? query.Identifier;
        return identifier.Any(char.IsAsciiDigit) && !identifier.Any(char.IsWhiteSpace) &&
            (Equal(identifier, document.Id) || Equal(identifier, document.EsasNo) || Equal(identifier, document.KararNo) ||
             Equal(identifier, document.Details?.GetValueOrDefault("ikn")));
    }

    private static bool MatchesOptional(string? expected, string value) => string.IsNullOrEmpty(expected) || Equal(expected, value);
    private static bool Equal(string expected, string? value) => string.Equals(expected, value, StringComparison.OrdinalIgnoreCase);

    private static (bool Phrase, int Terms, bool Inflected) Match(string field, RankQuery query, bool allowSuffixes = false)
    {
        if (query.Terms.Count == 0 || field.Length == 0)
            return default;
        var words = Words(field);
        var tokens = words.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        var matched = query.Terms.Count(tokens.Contains);
        var extra = allowSuffixes ? query.Terms.Count(term => !tokens.Contains(term) && HasInflection(term, tokens)) : 0;
        return (ContainsPhrase(words, query.Phrase), matched + extra, extra > 0);
    }

    // Folded Turkish case endings count as term evidence only, never as a phrase or identifier.
    private static readonly string[] Endings =
        ["i", "u", "a", "e", "yi", "yu", "ya", "ye", "in", "un", "nin", "nun", "ini", "unu",
         "ina", "una", "inda", "unde", "inin", "unun", "dan", "den", "tan", "ten", "lar", "ler"];

    private static bool HasInflection(string term, HashSet<string> tokens) =>
        term.Length >= 4 && term.All(char.IsLetter) && Endings.Any(ending => tokens.Contains(term + ending));

    private static string Words(string value) => string.Join(' ', Word().Matches(SearchText.FoldTurkish(value)).Select(match => match.Value));

    private static bool ContainsPhrase(string words, string phrase) =>
        phrase.Length != 0 && (" " + words + " ").Contains(" " + phrase + " ", StringComparison.Ordinal);

    private static string TakePassage(string text)
    {
        if (text.Length <= PassageLimit)
            return text;
        var end = char.IsLowSurrogate(text[PassageLimit]) ? PassageLimit - 1 : PassageLimit;
        return text[..end];
    }

    private sealed class RankQuery
    {
        private readonly DateOnly? from;
        private readonly DateOnly? to;

        internal RankQuery(SearchRequest request)
        {
            Request = request;
            var filters = request.Filters;
            Law = request.LawLocator;
            Identifier = EGovernmentTenderClient.Registration(request.Query) ??
                EGovernmentBoardClient.Decision(request.Query) ?? request.Query;
            Phrase = Words(filters.DocumentText ?? filters.RationaleText ?? filters.BulletinText ?? request.Query);
            Terms = Phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(term => !StopWords.Contains(term)).ToHashSet(StringComparer.Ordinal);
            Court = Words(filters.Court ?? "");
            from = SearchRequest.TryDate(filters.From, out var earliest) ? earliest : null;
            to = SearchRequest.TryDate(filters.To, out var latest) ? latest : null;
        }

        internal SearchRequest Request { get; }
        internal LawQuery? Law { get; }
        internal string Identifier { get; }
        internal string Phrase { get; }
        internal HashSet<string> Terms { get; }
        internal string Court { get; }
        internal bool HasDateFilter => from.HasValue || to.HasValue;

        internal bool MatchesDate(string value) =>
            HasDateFilter && SearchSourceCards.TryDecisionDate(value, out var date) &&
            (!from.HasValue || date >= from.Value) && (!to.HasValue || date <= to.Value);
    }

    [GeneratedRegex(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant)]
    private static partial Regex Word();
}
