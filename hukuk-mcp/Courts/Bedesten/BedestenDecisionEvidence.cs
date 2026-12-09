using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class BedestenDecisionEvidence
{
    private const int HeaderCharacters = 1_200;

    internal static void Verify(SearchDocument document)
    {
        var header = SearchText.FoldTurkish(document.Text[..Math.Min(document.Text.Length, HeaderCharacters)]);
        if (!DocketMatches(header, document) ||
            !CitationMatches(header, Number(), document.KararNo) ||
            !ContainsCourt(header, document.Court) ||
            !ContainsDate(header, document.Text, document.DecisionDate))
            throw CourtDecisionEvidence.Mismatch();
    }

    internal static void VerifyReference(SearchDocument document)
    {
        var header = SearchText.FoldTurkish(document.Text[..Math.Min(document.Text.Length, HeaderCharacters)]);
        var compact = CompactHeading().Match(header);
        if (!compact.Success ||
            !CourtDecisionEvidence.SameCourt(Whitespace().Replace(compact.Groups["court"].Value, " "), document.Court) ||
            Whitespace().Replace(compact.Groups["docket"].Value, "") != document.EsasNo ||
            Whitespace().Replace(compact.Groups["decision"].Value, "") != document.KararNo ||
            !ContainsDate(header, document.Text, document.DecisionDate))
            throw CourtDecisionEvidence.Mismatch();
    }

    private static bool DocketMatches(string header, SearchDocument document)
    {
        if (document.Source != CourtDecisionSources.UyapPrecedent ||
            !SearchText.FoldTurkish(document.Court).Contains("bolge adliye mahkemesi", StringComparison.Ordinal))
            return CitationMatches(header, Docket(), document.EsasNo);

        var label = RegionalFileLabel().Match(header);
        if (!label.Success)
            return CitationMatches(header, Docket(), document.EsasNo);

        // Emsal appeal judgments can publish their own docket under DOSYA NO.
        var file = RegionalFileNumber().Match(header);
        return file.Success && file.Index == label.Index && ContainsCourt(header[..file.Index], document.Court) &&
            CitationMatches(header, RegionalDocket(), document.EsasNo);
    }

    private static bool CitationMatches(string text, Regex pattern, string expected)
    {
        if (!CourtPortalSearchClient.IsCitation(expected))
            return false;
        var headings = pattern.Matches(text);
        return headings.Count > 0 &&
            headings.All(match => match.Groups["year"].Value + "/" + match.Groups["order"].Value == expected);
    }

    private static bool ContainsCourt(string text, string court)
    {
        var name = Words().Replace(SearchText.FoldTurkish(court), " ").Trim();
        return name.Length > 0 && (" " + Words().Replace(text, " ") + " ").Contains(" " + name + " ", StringComparison.Ordinal);
    }

    private static bool ContainsDate(string header, string fullDocument, string value)
    {
        if (!SearchSourceCards.TryDecisionDate(value, out var date))
            return false;
        var headings = HeaderDates().Matches(header);
        if (headings.Count > 0)
            return headings.All(match => DateMatches(match.Groups["date"].Value, date));
        if (DateLabel().IsMatch(header))
            return ContainsWrittenDate(header, date);
        var tail = SearchText.FoldTurkish(fullDocument[^Math.Min(fullDocument.Length, 4_500)..]);
        var ruling = RulingDates().Matches(tail).LastOrDefault();
        return ruling is not null && DateMatches(ruling.Groups["date"].Value, date);
    }

    private static bool DateMatches(string value, DateOnly expected)
    {
        var candidate = Whitespace().Replace(value, "");
        return (SearchSourceCards.TryDecisionDate(candidate, out var observed) ||
            SearchSourceCards.TryDecisionDate(candidate.Replace('-', '.'), out observed)) && observed == expected;
    }

    private static bool ContainsWrittenDate(string text, DateOnly date)
    {
        var culture = CultureInfo.GetCultureInfo("tr-TR");
        var written = SearchText.FoldTurkish(date.ToString("d MMMM yyyy", culture));
        return (" " + Words().Replace(text, " ") + " ").Contains(" karar tarihi " + written + " ", StringComparison.Ordinal);
    }

    private const string DocketLabel = @"\besas\s*(?:no|sayisi)\s*[:.]?\s*";
    private const string FileLabel = @"^[ \t]*dosya[ \t]+no\b[ \t]*[:.]?[ \t]*";
    private const string CitationValue = @"(?<year>[0-9]{4})\s*/\s*(?<order>[0-9]{1,12})(?![0-9])";

    [GeneratedRegex(@"\A\s*(?<court>[\p{L}\p{N}.\s]{1,100}?)\s+(?<docket>[0-9]{4}\s*/\s*[0-9]{1,12})\s+e\.\s*,\s*(?<decision>[0-9]{4}\s*/\s*[0-9]{1,12})\s+k\.\s*[""“”]?ictihat\s+metni\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CompactHeading();

    [GeneratedRegex(DocketLabel + CitationValue, RegexOptions.CultureInvariant)]
    private static partial Regex Docket();

    [GeneratedRegex(FileLabel, RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex RegionalFileLabel();

    [GeneratedRegex(FileLabel + CitationValue, RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex RegionalFileNumber();

    [GeneratedRegex("(?:" + DocketLabel + "|" + FileLabel + ")" + CitationValue, RegexOptions.CultureInvariant | RegexOptions.Multiline)]
    private static partial Regex RegionalDocket();

    [GeneratedRegex(@"\bkarar\s*(?:no|sayisi)\s*[:.]?\s*(?<year>[0-9]{4})\s*/\s*(?<order>[0-9]{1,12})(?![0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex Number();

    private const string NumericDate = @"(?<date>[0-9]{4}-[0-9]{2}-[0-9]{2}|[0-9]{1,2}\s*[./-]\s*[0-9]{1,2}\s*[./-]\s*[0-9]{4})\b";

    [GeneratedRegex(@"\bkarar\s+tarihi\s*[:.]?\s*" + NumericDate, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HeaderDates();

    [GeneratedRegex(@"\bkarar\s+tarihi\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DateLabel();

    [GeneratedRegex(@"\b" + NumericDate + @"\s+tarihinde[\p{L}\s,]{0,100}\bkarar\s+verildi\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RulingDates();

    [GeneratedRegex(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Words();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Whitespace();
}
