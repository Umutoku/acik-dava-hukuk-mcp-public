using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.SourcePlanningCapabilities;

namespace AcikDava.HukukMcp;

internal sealed partial class SourceSearchPlan
{
    private const string ChooseIdentifier = "Bir belge numarası seçin.";

    private PlanCandidate? InstitutionLocator(LegalQuestion question, string source)
    {
        if (source == GibTaxSearchClient.Source)
            return TaxCandidate(question);
        if (source is not (AgencyDecisionSearchClient.Kvkk or AgencyDecisionSearchClient.Competition or LaborStandardsSearchClient.Sgk))
            return null;
        var numbers = InstitutionNumber().Matches(PublisherWording.Numbers(question.Text));
        if (numbers.Count > 1)
            return Candidate(source, null, IdentifierMode, ChooseIdentifier);
        if (numbers.Count == 1)
        {
            var date = LegislativeDates.Day(question.Folded);
            return Candidate(source, numbers[0].Value, filters: new(From: date, To: date));
        }
        if (source == LaborStandardsSearchClient.Sgk && question.Has("yonetmelik") &&
            question.Folded.Contains("sosyal sigorta", StringComparison.Ordinal))
            return Candidate(source, "yonetmelik:sosyal sigorta");
        return null;
    }

    private PlanCandidate TaxCandidate(LegalQuestion question)
    {
        var date = LegislativeDates.Day(question.Folded);
        var filters = new SearchFilters(From: date, To: date, LawNumber: question.Law?.Number);
        var codes = CircularNumber().Matches(PublisherWording.Numbers(question.Text));
        if (codes.Count > 1) return Candidate(GibTaxSearchClient.Source, null, IdentifierMode, ChooseIdentifier);
        var agencyId = ReadNumber(question, @"\b([1-9][0-9]{0,7})\s+kimlikli");
        var query = codes.Count == 1 ? codes[0].Value : agencyId?.ToString();
        if (query is null && (date is not null || question.Law is not null))
            query = question.Has("ozelge") ? GibTaxCatalogue.Ruling : question.Has("sirkuler") ? GibTaxCatalogue.Circular : null;
        return Candidate(GibTaxSearchClient.Source, query ?? StripPublisher(question.Text, "GİB"), filters: filters);
    }

    private PlanCandidate AdvertisingCandidate(LegalQuestion question)
    {
        var issue = ReadNumber(question, @"\b([1-9][0-9]{0,4})\s+sayili");
        var section = BulletinSection().Match(question.Text);
        var filters = new SearchFilters(BulletinText: section.Success ? section.Groups[1].Value.Trim() : null);
        return Candidate(BulletinSources.Advertising, issue?.ToString(), IdentifierMode,
            issue is null ? "Reklam Kurulu bülten sayısı" : null, filters: filters);
    }

    private PlanCandidate[] ProcurementLocators(LegalQuestion question)
    {
        if (question.Text.Contains("://", StringComparison.Ordinal)) return [];
        var notices = DirectNotice().Matches(PublisherWording.Notices(question.Text));
        if (question.Has("meb") && notices.Count > 0)
            return notices.Count == 1
                ? [Candidate(ProcurementSources.MebNotice, notices[0].Value.ToUpperInvariant(), IdentifierMode)]
                : [Candidate(ProcurementSources.MebNotice, null, IdentifierMode, ChooseIdentifier)];

        var items = new List<PlanCandidate>();
        var numbers = ProcurementNumber().Matches(PublisherWording.Numbers(question.Text))
            .Select(m => m.Value.ToUpperInvariant()).Distinct().ToArray();
        var decisions = numbers.Where(n => ProcurementSearchClient.DecisionNumber().IsMatch(n)).ToArray();
        var registrations = numbers.Where(n => ProcurementSearchClient.RegistrationNumber().IsMatch(n)).ToArray();
        if (decisions.Length > 1 || registrations.Length > 1)
            return [Candidate(registrations.Length > 1 ? ProcurementSources.Tenders : ProcurementSources.Decisions,
                null, IdentifierMode, ChooseIdentifier)];
        if (decisions is [var decision])
            items.Add(ProcurementSearchCandidate(ProcurementSources.Decisions,
                ProcurementSources.EGovernmentQueryPrefix + " " + decision, ProcurementSources.EGovernmentBoardPortal));
        var bulletin = question.Has("bulten", "bulteni");
        if (registrations is [var ikn] && (!bulletin || question.Has("devlet", "edevlet")))
            items.Add(ProcurementSearchCandidate(ProcurementSources.Tenders,
                ProcurementSources.EGovernmentQueryPrefix + " " + ikn, ProcurementSources.EGovernmentTenderPortal));
        if (bulletin)
            items.Add(Candidate(ProcurementSources.Bulletin, null, LocalDocumentMode, "Seçili Kamu İhale Bülteni PDF’leri")
                with { SourceUrl = ProcurementSources.BulletinPortal });
        return items.ToArray();
    }

    private static string CourtTopic(LegalQuestion question, string fallback)
    {
        if (LegalTopic.PreserveWording(question)) return fallback;
        if (PublisherWording.QuotedTopic(question.Text) is { Length: > 1 } phrase)
        {
            // Bedesten and the Constitutional Court distinguish a phrase from separate terms.
            if (phrase.Contains(' ') && question.Has("yargitay", "danistay", "aym"))
                return $"\"{phrase}\"";
            return phrase;
        }
        var text = question.Folded;
        if (question.Has("sayistay") && question.Has("ihale")) return "ihale";
        if (question.Has("aym") && question.Has("mulkiyet")) return "mülkiyet";
        if (text.Contains("uyusmazlik mahkeme") && question.Has("kamulastirma", "kamulastirmada")) return "kamulaştırma";
        if (question.Has("uyap") && text.Contains("ise iade")) return "işe iade";
        return LegalTopic.ForContent(question, court: true) ?? fallback;
    }

    [GeneratedRegex(@"(?<![\w/])(?:[0-9]{2}-[0-9]{1,3}/[0-9]+-[0-9]+|[12][0-9]{3}/[1-9][0-9]{0,7})(?![\w/-])")]
    private static partial Regex InstitutionNumber();

    [GeneratedRegex(@"\b[A-Za-z]{2,8}(?:-[0-9]+)?/[0-9]{4}-[0-9]+\b")]
    private static partial Regex CircularNumber();

    [GeneratedRegex(@"bülteninde\s+(.+?)\s+bölüm", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BulletinSection();

    [GeneratedRegex(@"\b[0-9]{2}[Dd][Tt][0-9]{5,9}\b")]
    private static partial Regex DirectNotice();

    [GeneratedRegex(@"(?<![\w/])20[0-9]{2}/(?:[A-Za-z]{2}(?:\.[A-Za-z]{1,4})?-)?[1-9][0-9]{0,8}(?![\w/-])")]
    private static partial Regex ProcurementNumber();
}
