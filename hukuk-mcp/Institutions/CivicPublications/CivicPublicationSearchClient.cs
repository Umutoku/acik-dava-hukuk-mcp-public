using static AcikDava.HukukMcp.CivicPublicationRecords;

namespace AcikDava.HukukMcp;

internal sealed class CivicPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new CivicPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Ysk = "ysk";
    internal const string Sbb = "sbb-yillik";
    internal const string Inhak = "inhak-aihm";
    internal const string Aym = "aym-political";
    private const int PageSize = 5;
    private const int HtmlLimit = 2 * 1024 * 1024;
    private const int PdfLimit = 3 * 1024 * 1024;
    private const int ProgrammeLimit = 24 * 1024 * 1024;
    private const string FirstPresidentialProgrammeYear = "2019";
    private const string Html = "text/html";
    private const string Pdf = "application/pdf";
    private const string Verified = "official-document-verified";
    private const string Linked = "official-index-linked-document";

    internal static bool Supports(string? source) => source is Ysk or Sbb or Inhak or Aym;

    internal static bool IsYskLookup(string query) => CourtPortalSearchClient.IsCitation(query) ||
        YskGazetteSearchClient.ParseQuery(query) is not null || YskPublishedDecision.Parse(query) is not null;

    internal static bool IsYskBrowserQuery(string? query) =>
        query is not null && SearchRequest.IsPublicQuery(query) && query.Any(char.IsLetter) &&
        !query.Contains(':') && !query.Contains('|') && !IsYskLookup(query);

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var valid = source switch
        {
            Sbb => query.Length == 4 && query.All(char.IsAsciiDigit),
            Inhak => HudocMetadataClient.IsHudocMetadataId(query + " ENG") && !query.StartsWith("003-", StringComparison.Ordinal),
            Ysk => IsYskLookup(query),
            _ => CourtPortalSearchClient.IsCitation(query)
        };
        if (!valid)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.CivicPublicationQuery));
        var remainingFilters = source switch
        {
            Aym => filters with { EsasNo = null, KararNo = null },
            Ysk when YskGazetteSearchClient.ParseQuery(query) is not null &&
                     filters.Supplement is >= 0 and <= GazetteArchiveClient.MaximumSupplement => filters with { Supplement = null },
            _ => filters
        };
        if (page != 1 || remainingFilters != new SearchFilters() ||
            source == Aym && filters.KararNo is { } decision && decision != query)
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.CivicPublicationFilters));
    }

    internal Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation) => request.Source switch
    {
        Ysk => SearchElection(request.Query, request.Filters.Supplement ?? 0, authorize, cancellation),
        Sbb => SearchProgramme(request.Query, authorize, cancellation),
        Inhak => SearchTranslation(request.Query, authorize, cancellation),
        Aym => new CivicPoliticalDecisions(transport, clock).Search(request, authorize, cancellation),
        _ => throw Changed()
    };

    private async Task<SearchPage> SearchElection(string query, int supplement, Action authorize, CancellationToken cancellation)
    {
        if (YskGazetteSearchClient.ParseQuery(query) is { } published)
            return await new YskGazetteSearchClient(transport, clock).Search(
                published.Number, published.Day, supplement, authorize, cancellation);
        if (YskPublishedDecision.Parse(query) is not { } decision)
            return Bounded(ElectionDecision);
        using var request = new HttpRequestMessage(HttpMethod.Get, decision.Address);
        var bytes = await transport.Fetch(request, PdfLimit, Pdf, cancellation, authorize);
        var proof = CivicPublicationParsers.VerifyPdf(ElectionDecision, decision.Number, bytes, cancellation);
        if (!proof.Verified || proof.DecisionDate is null ||
            decision.Number == YskPublishedDecision.SampleNumber && proof.DecisionDate != new DateOnly(2024, 1, 3))
            throw Unverified();
        var row = Record(Ysk, ElectionDecision, $"Yüksek Seçim Kurulu · {decision.Number}", decision.Address.AbsoluteUri, YskPublisher,
            decision.Number, proof, new() { ["indexUrl"] = YskIndex, ["documentId"] = decision.DocumentId });
        return One(row, ElectionDecision);
    }

    private async Task<SearchPage> SearchProgramme(string year, Action authorize, CancellationToken cancellation)
    {
        if (string.CompareOrdinal(year, FirstPresidentialProgrammeYear) < 0)
            return Bounded(Programme);
        using var index = new HttpRequestMessage(HttpMethod.Get, SbbIndex);
        var directory = await transport.Fetch(index, HtmlLimit, Html, cancellation, authorize);
        if (CivicPublicationParsers.ProgrammeAddress(directory, year) is not { } address)
            return new([], 0, PageSize, SearchScope: Programme, HasMore: false);

        using var attachment = new HttpRequestMessage(HttpMethod.Get, address);
        var bytes = await transport.FetchFollowing(index.RequestUri!, attachment, ProgrammeLimit, Pdf, cancellation);
        var proof = CivicPublicationParsers.VerifyPdf(Programme, year, bytes, cancellation);
        var metadata = new Dictionary<string, string> { ["programmeYear"] = year, ["indexUrl"] = SbbIndex };
        var verified = proof.Verified;
        if (ProgrammeGazette(year) is { } gazette)
        {
            var gazetteUrl = GazetteIndex(gazette.Date);
            metadata["gazetteIndexUrl"] = gazetteUrl;
            try
            {
                using var approval = new HttpRequestMessage(HttpMethod.Get, gazetteUrl);
                var publication = await transport.FetchFollowing(address, approval, HtmlLimit, Html, cancellation);
                metadata["approvalDecisionUrl"] = CivicPublicationParsers.ProgrammeApproval(
                    publication, year, gazette.Date, gazette.Issue, gazette.Approval).AbsoluteUri;
                metadata["gazettePublishedOn"] = Iso(gazette.Date);
                metadata["gazetteIssue"] = gazette.Issue;
                metadata["gazetteSupplement"] = "1";
                metadata["approvalDecisionNumber"] = gazette.Approval;
            }
            catch (ResearchFailure)
            {
                verified = false;
            }
        }
        var row = Record(Sbb, Programme, $"{year} Yılı Cumhurbaşkanlığı Yıllık Programı", address.AbsoluteUri, SbbPublisher,
            year, proof, metadata);
        return One(row, Programme, verified);
    }

    private async Task<SearchPage> SearchTranslation(string number, Action authorize, CancellationToken cancellation)
    {
        if (number != InhakSampleNumber)
            return Bounded(TranslatedDecision);
        using var request = new HttpRequestMessage(HttpMethod.Get, InhakPdf);
        var translation = await transport.Fetch(request, PdfLimit, Pdf, cancellation, authorize);
        var proof = CivicPublicationParsers.VerifyPdf(TranslatedDecision, number, translation, cancellation);
        if (proof.DecisionDate is not { } decisionDate || decisionDate != new DateOnly(2025, 1, 21))
            throw Unverified();

        var hudocQuery = number + " ENG";
        using var originalRequest = new HttpRequestMessage(HttpMethod.Get, HudocMetadataClient.HudocMetadataUrl(hudocQuery));
        var original = await transport.FetchFollowing(request.RequestUri!, originalRequest, 256 * 1024, "application/rss+xml", cancellation);
        // This HUDOC feed entry leaves its description's decision-type suffix empty.
        if (!CivicPublicationParsers.MatchesCourtFeed(original, number, decisionDate))
            throw Unverified();

        var result = Record(Inhak, TranslatedDecision, "Uzun ve diğerleri / Türkiye", InhakPdf, InhakPublisher, number, proof,
            new() { ["indexUrl"] = InhakIndex, ["noticeUrl"] = InhakSample, ["originalUrl"] = InhakOriginal,
                ["translationLanguage"] = "TUR", ["originalLanguage"] = "ENG", ["courtOriginalMatched"] = "true" });
        return One(result, TranslatedDecision);
    }

    private SearchDocument Record(string source, string kind, string title, string address, string publisher,
        string number, CivicPdfProof pdf, Dictionary<string, string> metadata)
    {
        metadata["documentKind"] = kind;
        metadata["proof"] = pdf.Verified ? Verified : Linked;
        return new SearchDocument($"{source}:{number}", source, title, address, publisher, "", number,
            Iso(pdf.DecisionDate), clock.GetUtcNow(), pdf.Hash) { Details = metadata };
    }

    private static SearchPage One(SearchDocument document, string scope, bool verified = true) =>
        new([document], 1, PageSize, SearchScope: scope, HasMore: false,
            IncompleteReason: verified ? null : ResearchMessages.Get(ResearchMessages.CivicPublicationIdentity));

    private static SearchPage Bounded(string scope) =>
        new([], 0, PageSize, SearchScope: scope, TotalKnown: false, HasMore: false,
            IncompleteReason: ResearchMessages.Get(ResearchMessages.CivicPublicationScope));

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.CivicPublicationResponse));
    internal static ResearchFailure Unverified() => new("identity-unverified", ResearchMessages.Get(ResearchMessages.CivicPublicationIdentity));
}
