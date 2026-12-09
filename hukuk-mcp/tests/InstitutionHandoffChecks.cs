using System.Text.Json;
using AcikDava.HukukMcp;

internal static class InstitutionHandoffChecks
{
    private const string Celex = "32016R0679";
    private const string Eli = "reg/2016/679/oj";
    private const string RegulationDate = "2016-04-27";
    private const string Hudoc = "hudoc-metadata";
    private const string English = "ENG";
    private static readonly string Digest = new('a', 64);

    internal static void Run()
    {
        AgencyPreview();
        EurLexHandoffs();
        HudocHandoffs();
        CuriaHandoffs();
        Console.WriteLine("Institution handoff OK · exact approved agency preview · original EUR-Lex text · unambiguous metadata citation · eligible HUDOC item");
    }

    private static void AgencyPreview()
    {
        const string kvkkId = "7595/2022-1358";
        const string competitionId = "86b560e4-d81c-405e-aedb-e61ce96b40f1";
        var kvkk = InstitutionResearchHandoffs.AgencyPreview(AgencyDecisionSearchClient.Kvkk,
            new("https://www.kvkk.gov.tr/Icerik/" + kvkkId), "summary");
        var competition = InstitutionResearchHandoffs.AgencyPreview(AgencyDecisionSearchClient.Competition,
            new("https://www.rekabet.gov.tr/Karar?kararId=" + competitionId), "decision-pdf-preview");
        AssertOfficial(kvkk, InstitutionRequest.PreviewTool, "kvkk", kvkkId, "summary");
        AssertOfficial(competition, InstitutionRequest.PreviewTool, "competition", competitionId, "decision-pdf-preview");
        if (InstitutionResearchHandoffs.AgencyPreview(AgencyDecisionSearchClient.Kvkk,
                new("https://example.invalid/Icerik/" + kvkkId), "summary") is not null ||
            InstitutionResearchHandoffs.AgencyPreview(AgencyDecisionSearchClient.Kvkk,
                new("https://www.kvkk.gov.tr/Icerik/" + kvkkId + "?changed=1"), "summary") is not null)
            throw new Exception("The agency handoff accepted an unverified official endpoint.");
    }

    private static void EurLexHandoffs()
    {
        var record = Document("eu-legislation", Celex, RegulationDate, English, "cellar-metadata-only");
        var result = InstitutionResearchHandoffs.Attach(new(CitationRequest.EurLex, Eli), [record], Digest).Single();
        var next = result.NextAction;
        if (next is null || next.Tool != PublicCatalogServer.SearchTool ||
            next.ApprovalFlag != ResearchMcpOptions.SearchApprovalFlag ||
            next.Coverage != InstitutionResearchHandoffs.CellarTextCoverage ||
            SearchRequest.Parse(next.Arguments) is not { Source: EuropeanPublicationSearchClient.LegislationSource, Query: "32016R0679 | ENG", Page: 1 } request ||
            next.ApprovalArguments is not { } approved || SearchRequest.Parse(approved) != request)
            throw new Exception("The official original regulation text query lost its identity or approval.");
        AssertCitation(result.CitationVerifyArguments, CitationRequest.EurLex, Eli, RegulationDate, English, Digest);

        var metadata = InstitutionResearchHandoffs.EuTextCitation(Celex, English, RegulationDate);
        if (metadata is null || metadata.Tool != CitationRequest.Tool ||
            metadata.Coverage != "metadata" || metadata.ApprovalFlag != ResearchMcpOptions.OfficialApprovalFlag ||
            metadata.ApprovalArguments is not { } metadataApproval ||
            InstitutionRequest.Approval(metadataApproval) != new InstitutionRequest(CitationRequest.EurLex, Celex))
            throw new Exception("The EU text citation did not scope its metadata approval.");
        AssertCitation(metadata.Arguments, CitationRequest.EurLex, Celex, RegulationDate, English, null);
        if (InstitutionResearchHandoffs.EuTextCitation(Celex, "FRA", RegulationDate) is not null ||
            InstitutionResearchHandoffs.EuTextCitation("02016R0679-20160504", English, "2016-05-04") is not null)
            throw new Exception("Unsupported language or consolidation was presented as verifiable by the English metadata endpoint.");
    }

    private static void HudocHandoffs()
    {
        const string application = "43835/11";
        const string item = "001-145466";
        var judgment = Document("hudoc-judgment", application, "2014-07-01", English,
            "hudoc-official-language-metadata", "https://hudoc.echr.coe.int/eng?i=" + item);
        var summary = judgment with { Kind = "hudoc-summary", SourceUrl = "https://hudoc.echr.coe.int/eng?i=002-9952" };
        var unknown = judgment with { SourceUrl = judgment.SourceUrl + "&other=1" };
        var request = new InstitutionRequest(Hudoc, application + " " + English);
        var results = InstitutionResearchHandoffs.Attach(request, [summary, judgment, unknown], Digest);
        AssertOfficial(results[1].NextAction, InstitutionRequest.PreviewTool, "hudoc", item, "original-or-translation-unverified");
        if (results[0].NextAction is not null || results[2].NextAction is not null ||
            results.Any(row => row.CitationVerifyArguments is not null) ||
            InstitutionResearchHandoffs.Attach(request with { Identifier = application + " TUR" },
                [judgment with { Language = "TUR" }], Digest).Single().NextAction is not null)
            throw new Exception("A HUDOC summary, invalid link, translation or unsupported verifier produced a ready action.");
    }

    private static void CuriaHandoffs()
    {
        const string ecli = "ECLI:EU:C:2020:559";
        const string decisionDate = "2020-07-16";
        var decision = Document("eu-judgment", "C-311/18", decisionDate, English, "cellar-english-metadata") with { Ecli = ecli };
        var summary = decision with { Kind = InfoCuriaClient.SummaryKind, Celex = "62018CJ0311_RES" };
        var ecliRequest = new InstitutionRequest(CitationRequest.InfoCuria, ecli);
        var unambiguous = InstitutionResearchHandoffs.Attach(ecliRequest, [decision, summary], Digest);
        AssertCitation(unambiguous[0].CitationVerifyArguments, CitationRequest.InfoCuria, ecli, decisionDate, English, Digest);
        if (unambiguous[1].CitationVerifyArguments is not null ||
            InstitutionResearchHandoffs.Attach(ecliRequest with { Identifier = decision.Number }, [decision, summary], Digest)
                .Any(row => row.CitationVerifyArguments is not null))
            throw new Exception("An InfoCuria summary or ambiguous case-number record received citation arguments.");
    }

    private static OfficialPublicDocument Document(string kind, string number, string date,
        string language, string coverage, string? url = null) =>
        new("Fixture", kind, number, date, language, coverage, "", url);

    private static void AssertOfficial(ResearchToolHandoff? handoff, string tool, string source, string identifier, string coverage)
    {
        var expected = new InstitutionRequest(source, identifier);
        if (handoff is null || handoff.Tool != tool || handoff.Coverage != coverage ||
            handoff.ApprovalFlag != ResearchMcpOptions.OfficialApprovalFlag ||
            InstitutionRequest.Parse(tool, handoff.Arguments) != expected ||
            handoff.ApprovalArguments is not { } approval || InstitutionRequest.Approval(approval) != expected)
            throw new Exception("Incorrect official source handoff.");
    }

    private static void AssertCitation(JsonElement? arguments, string kind, string identifier, string date, string language, string? digest)
    {
        if (arguments is not { } value || CitationRequest.Parse(value).Claims is not [var claim] ||
            claim.Kind != kind || claim.Identifier != identifier || claim.Date != date ||
            claim.Language != language || claim.Sha256 != digest || claim.Passage is not null)
            throw new Exception("Institutional citation arguments mixed body and catalogue evidence or lost identity.");
    }
}
