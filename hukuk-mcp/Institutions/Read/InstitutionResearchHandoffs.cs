using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class InstitutionResearchHandoffs
{
    internal const string CellarTextCoverage = "official-text-extraction";
    internal const string MetadataCoverage = "metadata";
    private const string CompetitionDecisionPrefix = "?kararId=";
    private const string KvkkContentPrefix = "/Icerik/";
    private const string HudocItemPrefix = "https://hudoc.echr.coe.int/eng?i=";
    private const string HudocPdfCoverage = "original-or-translation-unverified";
    private const string English = "ENG";

    internal static ResearchToolHandoff? AgencyPreview(string source, Uri document, string coverage)
    {
        if (!OfficialInstitutionAddresses.OfficialPublicRequest(document))
            return null;
        return source switch
        {
            AgencyDecisionSearchClient.Kvkk when document.AbsolutePath.StartsWith(KvkkContentPrefix, StringComparison.Ordinal) =>
                ResearchToolHandoff.ForOfficial(InstitutionRequest.PreviewTool, "kvkk", document.AbsolutePath[KvkkContentPrefix.Length..], coverage),
            AgencyDecisionSearchClient.Competition when document.Query.StartsWith(CompetitionDecisionPrefix, StringComparison.Ordinal) =>
                ResearchToolHandoff.ForOfficial(InstitutionRequest.PreviewTool, "competition", document.Query[CompetitionDecisionPrefix.Length..], coverage),
            _ => null
        };
    }

    internal static ResearchToolHandoff? EuTextCitation(string celex, string language, string date)
    {
        // The citation endpoint supplies English catalogue metadata for original acts only.
        if (language != English || !EurLexClient.IsEurLexId(celex) || !SearchRequest.TryDate(date, out _))
            return null;
        return new(CitationRequest.Tool, CitationArguments(CitationRequest.EurLex, celex, date, language),
            MetadataCoverage, ResearchMcpOptions.OfficialApprovalFlag,
            ResearchToolHandoff.OfficialApproval(CitationRequest.EurLex, celex));
    }

    internal static OfficialPublicDocument[] Attach(InstitutionRequest request, OfficialPublicDocument[] documents, string sha256) =>
        request.Source switch
        {
            CitationRequest.EurLex => WithEurLexHandoffs(request, documents, sha256),
            CitationRequest.InfoCuria => documents.Select(document => document with
            {
                CitationVerifyArguments = CanCiteCuria(request.Identifier, documents, document)
                    ? CitationArguments(request.Source, request.Identifier, document.Date, document.Language, sha256)
                    : null
            }).ToArray(),
            "hudoc-metadata" => documents.Select(document => document with { NextAction = HudocPreview(document) }).ToArray(),
            _ => documents
        };

    private static OfficialPublicDocument[] WithEurLexHandoffs(InstitutionRequest request, OfficialPublicDocument[] documents, string sha256)
    {
        if (documents is not [var document])
            return documents;
        var next = ResearchToolHandoff.ForSearch(
            new(EuropeanPublicationSearchClient.LegislationSource, document.Number + " | " + document.Language, 1, new()),
            CellarTextCoverage);
        return [document with
        {
            NextAction = next,
            CitationVerifyArguments = CitationArguments(request.Source, request.Identifier, document.Date, document.Language, sha256)
        }];
    }

    private static bool CanCiteCuria(string identifier, OfficialPublicDocument[] documents, OfficialPublicDocument document) =>
        InfoCuriaClient.VerifiableDocuments(identifier, documents)
            .Where(item => item.Date == document.Date && item.Language == document.Language)
            .ToArray() is [var unique] && unique == document;

    private static ResearchToolHandoff? HudocPreview(OfficialPublicDocument document)
    {
        if (document.Kind is not ("hudoc-judgment" or "hudoc-decision") ||
            document.Language is not (English or "FRE") ||
            document.SourceUrl is not { } url ||
            !url.StartsWith(HudocItemPrefix, StringComparison.Ordinal))
            return null;
        return ResearchToolHandoff.ForOfficial(InstitutionRequest.PreviewTool, "hudoc", url[HudocItemPrefix.Length..], HudocPdfCoverage);
    }

    private static JsonElement CitationArguments(string kind, string identifier, string date, string language, string? sha256 = null)
    {
        var claim = new Dictionary<string, string>
        {
            ["key"] = kind,
            ["kind"] = kind,
            ["identifier"] = identifier,
            ["date"] = date,
            ["language"] = language
        };
        if (sha256 is not null)
            claim["sha256"] = sha256;
        return JsonSerializer.SerializeToElement(new { claims = new[] { claim } });
    }
}
