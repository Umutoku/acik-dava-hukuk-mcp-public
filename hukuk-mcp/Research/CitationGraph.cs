using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class CitationGraph
{
    private const string Verified = PublicCitationVerifier.Verified;
    private const string Unresolved = PublicCitationVerifier.Unresolved;
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(300);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly Regex CourtPunctuation = new(@"[^\p{L}\d]+", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly IReadOnlyDictionary<string, string> StatuteNames = new Dictionary<string, string>
    {
        ["6100"] = @"hmk|hukuk muhakemeleri kanunu",
        ["6098"] = @"tbk|türk borçlar kanunu",
        ["4721"] = @"tmk|türk medeni kanunu",
        ["2004"] = @"iik|[iİ]cra ve [iİ]fl[aâ]s kanunu",
        ["4857"] = @"[iİ]ş kanunu"
    };

    internal static CitationGraphResult Build(IReadOnlyList<CitationCheck> checks, IReadOnlyList<CitationLink> requested)
    {
        var links = new List<CitationEdge>();
        var expected = requested.ToHashSet();
        foreach (var source in checks)
        {
            foreach (var target in checks)
            {
                var link = new CitationLink(source.Claim.Key, target.Claim.Key);
                var passage = source.Status == Verified && target.Status == Verified &&
                              source.Evidence is { } from && target.Evidence is { } to &&
                              (from.Source != to.Source || from.Identifier != to.Identifier || from.Article != to.Article)
                    ? FindLink(from, to)
                    : null;
                if (passage is not null)
                    links.Add(new(link.From, link.To, Verified, source.Evidence!.Url, passage, null));
                else if (expected.Contains(link))
                    links.Add(new(link.From, link.To, Unresolved, source.Evidence?.Url, null,
                        source.Status != Verified || target.Status != Verified ? "unverified-node" : "link-not-attested"));
            }
        }

        var verified = links.Where(link => link.Status == Verified).ToArray();
        return new(links.Select(link => link with
        {
            InCycle = link.Status == Verified && HasPath(link.To, link.From, verified)
        }).ToArray());
    }

    internal static string NormalizeCourt(string text) =>
        CourtPunctuation.Replace(SearchText.FoldTurkish(text), " ").Trim();

    internal static string? FindPassage(string body, string claimed)
    {
        var text = Normalize(body);
        var needle = Normalize(claimed);
        var index = text.IndexOf(needle, StringComparison.Ordinal);
        return index < 0 ? null : text.Substring(index, needle.Length);
    }

    private static string? FindLink(CitationEvidence from, CitationEvidence to)
    {
        if (string.IsNullOrWhiteSpace(from.Body))
            return null;
        var text = Normalize(from.Body);
        var pattern = LinkPattern(from, to);
        if (pattern is null)
            return null;
        try
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
            return match.Success ? match.Value : null;
        }
        catch (RegexMatchTimeoutException)
        {
            return null;
        }
    }

    private static string? LinkPattern(CitationEvidence from, CitationEvidence to)
    {
        if (to.Ecli is { } ecli)
            return Bounded(Regex.Escape(ecli));
        if (to.Celex is { } celex)
        {
            var aliases = to.Eli is { } eli
                ? $@"{Regex.Escape(celex)}|https://(?:eur-lex\.europa\.eu|data\.europa\.eu)/eli/{Regex.Escape(CitationRequest.EurLexIdentifier(eli))}"
                : Regex.Escape(celex);
            return Bounded(aliases);
        }
        if (to.Court is { Length: > 0 } court && to.EsasNo is { } docket && to.KararNo is { } decision)
        {
            var parts = CourtPunctuation.Replace(court, " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
                return null;
            var courtLabel = string.Join(@"[\s.]+", parts.Select(Regex.Escape));
            var docketPattern = NumberLabel(docket, "esas", "e");
            var decisionPattern = NumberLabel(decision, "karar", "k");
            var explicitCourt = $@"{courtLabel}[^;]{{0,120}}?{docketPattern}[\s,;–-]*{decisionPattern}";
            if (from.Source != to.Source || from.Court is not { Length: > 0 } citingCourt ||
                NormalizeCourt(citingCourt) != NormalizeCourt(court) ||
                !SearchSourceCards.TryDecisionDate(to.Date, out var date))
                return Bounded(explicitCourt);

            // Published decisions sometimes identify their own prior ruling by chamber-relative wording.
            var dateLabel = Regex.Escape(date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
            var sameChamber = $@"dairece\s+verilen\s+{dateLabel}\s+tarihli\s+ve\s+{docketPattern}[\s,–-]*{decisionPattern}";
            return Bounded($@"{explicitCourt}|{sameChamber}");
        }
        if (to.Article is not { } address || to.Source is not (LegislativeSources.Law or LegislativeSources.History))
            return null;

        var law = Regex.Escape(to.Identifier);
        var namedLaw = StatuteNames.TryGetValue(to.Identifier, out var name) ? $@"|(?:{name})[’']?[a-zçğıöşüİ]{{0,5}}" : "";
        var article = Regex.Escape(address[(address.LastIndexOf(' ') + 1)..]);
        var modifier = address.Contains("madde ", StringComparison.Ordinal) ? address[..address.IndexOf("madde ", StringComparison.Ordinal)] : "";
        var prefix = modifier.Length == 0 ? "" : Regex.Escape(modifier);
        var formalLaw = $@"(?:{law}\s+sayılı(?:\s+[\p{{L}}’'-]+){{0,12}}?(?:\s+\({law}\s+sayılı[\p{{L}}\s]{{1,50}}\))?|{law}(?=\s+{prefix}madde){namedLaw})";
        var articleTail = $@"{article}(?![0-9a-zA-Z]|/[A-Za-z])(?:/[0-9]+(?:[-/][a-zA-Z0-9]+)*)?\.?(?:\s+[\p{{L}}]+)?\s+madd(?:e|esi|esinin|esine|esinde|esini|eleri)";
        return Bounded($@"{formalLaw}\s+(?:(?:{prefix}madde\s+{article}(?!/[A-Za-z])|{prefix}{articleTail}))");
    }

    private static string Number(string identifier) => Regex.Escape(identifier).Replace("/", @"\s*/\s*");
    private static string NumberLabel(string identifier, string label, string initial) =>
        $@"(?:(?:{label}|{initial}\.)\s*{Number(identifier)}|{Number(identifier)}\s*(?:{label}|{initial}\.))";
    private static string Bounded(string pattern) => @"(?<![\p{L}\d])(?:" + pattern + @")(?![\p{L}\d])";
    private static string Normalize(string value) => Whitespace.Replace(value.Normalize(), " ").Trim();

    private static bool HasPath(string origin, string destination, IReadOnlyList<CitationEdge> links)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>();
        pending.Push(origin);
        while (pending.TryPop(out var current))
        {
            if (current == destination)
                return true;
            if (visited.Add(current))
                foreach (var link in links.Where(link => link.From == current))
                    pending.Push(link.To);
        }
        return false;
    }
}

internal sealed record CitationGraphResult(CitationEdge[] Links);
internal sealed record CitationEdge(string From, string To, string Status, string? SourceUrl, string? Passage,
    string? Code, bool InCycle = false);
