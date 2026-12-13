using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.SourcePlanningCapabilities;

namespace AcikDava.HukukMcp;

internal sealed partial class SourceSearchPlan
{
    private const string ParagraphScope = "Bu kaynak maddenin tamamını getirir. İstenen fıkrayı metin içinde kontrol edin.";
    private const string Minutes = "tbmm-tutanak";
    private const string SuggestedLawScope = "Konuya göre önerilen kanun numarasıyla sınırlı arama. Tüm kanunları taramak için lawNumber filtresini kaldırın.";
    private const string TopicScope = "Tek kanunun resmî PDF’sinde yerel konu araması. Başlık ve metne göre en fazla 10 aday gösterilir. Kanun kapsamını ve madde metnini kontrol edin.";
    private const string Bills = "tbmm-teklif";
    private const string MinutesDates = "Tutanaklar için başlangıç ve bitiş tarihini from ve to alanlarında YYYY-AA-GG olarak belirtin.";

    private PlanCandidate[] LegislationCandidates(LegalQuestion question)
    {
        var date = LegislativeDates.Day(question.Folded);
        if (question.Has("resmi") && question.Has("gazete"))
        {
            var issue = ReadNumber(question, @"\b([1-9][0-9]{0,5})\s+sayili");
            return [Candidate(GazetteArchiveClient.Source, date ?? issue?.ToString(), IdentifierMode,
                date is null && issue is null ? "Resmî Gazete yayım tarihi veya arşiv sayısı" : null,
                PublicCatalogServer.SearchTool, new(IssueNumber: date is null ? null : issue))];
        }

        if (question.AmbiguousLaw)
            return [Candidate(LegislativeSources.Law, null, IdentifierMode, "Bir kanun ve tek bir madde seçin.")];
        if (question.Law is { } law)
        {
            if (law.Article is null && LegalTopic.ForContent(question) is { } phrase &&
                !StatuteDomain.NeedsContext(question, phrase))
                return [Candidate(LegislativeSources.Law, phrase, filters: new(SearchIn: "content", LawNumber: law.Number))];
            if (StatuteDomain.AllowsTopic(question) && StatuteTopic.HasTerms(question.Text))
                return [TopicCandidate(question, law.Number)];
            var current = Candidate(LegislativeSources.Law, law.Locator);
            if (law.Paragraph is not null)
                current = current with { ScopeWarning = ParagraphScope };
            if (law.Article is null || date is null || !question.Has("tarihinde", "tarihindeki", "yururlukteki", "surum", "surumunu"))
                return [current];
            var locator = law.Paragraph is null ? law.Locator : $"{law.Locator}/{law.Paragraph}";
            var historic = HistoricalCandidate(locator, date);
            return question.Has("bugunku", "guncel", "simdiki") ? [current, historic] : [historic];
        }

        var topic = LegalTopic.ForContent(question);
        if (question.AsksForLaw && StatuteDomain.AllowsTopic(question) &&
            (topic is null || StatuteScope.Suggest(question, topic) is null || StatuteDomain.NeedsContext(question, topic)) &&
            StatuteDomain.Suggest(question) is { } number && StatuteTopic.HasTerms(question.Text))
            return [TopicCandidate(question, number)];
        if (topic is not null && question.AsksForLaw && !question.Has("yonetmelik", "teblig"))
        {
            var scope = StatuteScope.Suggest(question, topic);
            var candidate = Candidate(LegislativeSources.Law, topic, filters: new(SearchIn: "content", LawNumber: scope));
            return [scope is null ? candidate : candidate with { ScopeWarning = SuggestedLawScope }];
        }
        return [Candidate(LegislativeSources.Law, LegalTopic.TrimRequest(question.Text))];
    }

    private PlanCandidate TopicCandidate(LegalQuestion question, string number) =>
        Candidate(LegislativeSources.Law, question.Text, filters: new(SearchIn: StatuteTopic.Mode, LawNumber: number))
            with { ScopeWarning = TopicScope };

    private static int? ReadNumber(LegalQuestion question, string pattern)
    {
        var matches = Regex.Matches(question.Folded, pattern, RegexOptions.CultureInvariant);
        return matches.Count == 1 && int.TryParse(matches[0].Groups[1].Value, out var number) ? number : null;
    }

    private PlanCandidate[] ParliamentCandidates(LegalQuestion question, bool explicitRange)
    {
        var query = question.Text;
        if (Guid.TryParseExact(query, "D", out _))
            return [Candidate(LegislativeSources.Rationale, query, IdentifierMode)];
        var dockets = ParliamentDocket().Matches(query).Select(m => m.Value).Distinct().Take(2).ToArray();
        if (dockets.Length > 1)
            return [Candidate(Bills, null, IdentifierMode, SingleParliamentDocket, PublicCatalogServer.SearchTool)];

        var candidates = new List<PlanCandidate>();
        var period = ReadNumber(question, @"\b([1-9][0-9]?)\.?\s*donem\b");
        var report = ReadNumber(question, @"\b([1-9][0-9]{0,5})\s+sira\s+sayili");
        if (dockets is [var docket])
            candidates.Add(Candidate(Bills, docket, IdentifierMode));
        if (question.Has("komisyon") && report is not null)
            candidates.Add(Candidate(LegislativeSources.Committee, report.ToString(), filters: new(Period: period)));
        if (question.Has("tutanak"))
        {
            var subject = MinutesSubject().Match(LegalTopic.TrimRequest(query));
            var topic = subject.Success ? subject.Groups["subject"].Value.Trim() : query;
            if (topic.EndsWith("ğini", StringComparison.Ordinal) || topic.EndsWith("ğını", StringComparison.Ordinal))
                topic = topic[..^2];
            var range = LegislativeDates.ParliamentRange(question.Folded, period);
            if (!explicitRange && range.From is null && LegislativeDates.NeedsRange(question.Folded))
                candidates.Add(Candidate(Minutes, null, requiredInput: MinutesDates, nextTool: PublicCatalogServer.SearchTool));
            else
                candidates.Add(Candidate(Minutes, topic, filters: range));
        }
        if (candidates.Count > 0) return candidates.ToArray();
        if (question.Has("gerekce"))
            return [Candidate(Bills, query), Candidate(LegislativeSources.Rationale, null, IdentifierMode,
                "Teklif UUID’si", PublicCatalogServer.SearchTool)];
        return [Candidate(Bills, query), Candidate(LegislativeSources.Committee, query), Candidate(Minutes, query)];
    }

    [GeneratedRegex(@"(?:tutanaklar[ıi]nda\s+(?<subject>.+)|TBMM['’]de\s+(?<subject>.+?)\s+[iİ]çin\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MinutesSubject();
}
