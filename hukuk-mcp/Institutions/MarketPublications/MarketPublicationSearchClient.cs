namespace AcikDava.HukukMcp;

internal sealed class MarketPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new MarketPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Tspb = "tspb";
    internal const string SpkPrinciple = "spk-ilke";
    private const int PageSize = 10;
    private const int IndexLimit = 2 * 1024 * 1024;
    private const int PdfLimit = 6 * 1024 * 1024;
    private const string Html = "text/html";
    private const string Partial = "partial";
    private const string IndexProof = "official-index-metadata";
    private const string LinkedProof = "official-index-linked-document";
    private const string DocumentProof = "official-document-verified";

    internal static bool Supports(string source) => source is Tspb or SpkPrinciple;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var selection = MarketPublicationQuery.Parse(source, query) ??
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.MarketPublicationQuery));
        if (filters with { From = null, To = null } != new SearchFilters() ||
            page != 1 && (selection.Number is not null || source == SpkPrinciple))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.MarketPublicationFilters));
    }

    internal Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var selection = MarketPublicationQuery.Parse(request.Source, request.Query)!;
        return request.Source == SpkPrinciple
            ? SearchSpk(request, selection, authorize, cancellation)
            : SearchTspb(request, selection, authorize, cancellation);
    }

    private async Task<SearchPage> SearchTspb(SearchRequest request, MarketPublicationQuery selection, Action authorize,
        CancellationToken cancellation)
    {
        var index = new Uri(selection.Kind == MarketPublicationKind.Circular
            ? MarketPublicationAddresses.TspbCirculars : MarketPublicationAddresses.TspbLetters);
        using var lookup = new HttpRequestMessage(HttpMethod.Get, index);
        var bytes = await transport.Fetch(lookup, IndexLimit, Html, cancellation, authorize);
        var directory = MarketPublicationDirectoryReader.ReadTspb(bytes, index, selection.Kind);
        var matches = directory.Rows.Where(row => selection.Matches(row, request.Filters)).ToArray();
        if (selection.Number is not null && matches is [var exact])
        {
            var record = await ReadTspbDocument(index, selection.Kind, exact, cancellation);
            return new([record], 1, PageSize, SearchScope: "official-tspb-publication", HasMore: false,
                IncompleteReason: record.Sha256.Length == 0 || record.State == Partial
                    ? Message(ResearchMessages.MarketPublicationIdentity) : null);
        }

        var page = matches.Skip((request.Page - 1) * PageSize).Take(PageSize)
            .Select(row => TspbRecord(row, index, selection.Kind)).ToArray();
        return new(page, matches.Length, PageSize, SearchScope: "official-tspb-directory",
            TotalKnown: !directory.Bounded, HasMore: request.Page * PageSize < matches.Length,
            IncompleteReason: directory.Bounded ? Message(ResearchMessages.MarketPublicationScope) : null);
    }

    private async Task<SearchDocument> ReadTspbDocument(Uri index, MarketPublicationKind kind, MarketPublicationRecord row,
        CancellationToken cancellation)
    {
        using var document = new HttpRequestMessage(HttpMethod.Get, row.Address);
        var detailBytes = await transport.FetchFollowing(index, document, IndexLimit, Html, cancellation);
        var address = MarketPublicationDirectoryReader.TspbDocument(detailBytes, row);
        if (address is null)
            return TspbRecord(row, index, kind);

        using var pdf = new HttpRequestMessage(HttpMethod.Get, address);
        var bytes = await transport.FetchFollowing(row.Address, pdf, PdfLimit, RegulatorDecisionDocument.PdfMediaType, cancellation);
        var proof = MarketPublicationPdf.VerifyTspb(kind, row, bytes, cancellation);
        return TspbRecord(row with { Address = address }, index, kind, proof);
    }

    private async Task<SearchPage> SearchSpk(SearchRequest request, MarketPublicationQuery selection, Action authorize,
        CancellationToken cancellation)
    {
        const string scope = "official-spk-principle-document";
        Uri? index = null;
        MarketSpkIndexRecord? listed = null;
        var file = selection.FileId;
        if (file is null)
        {
            index = new Uri(MarketPublicationAddresses.SpkSearch + Uri.EscapeDataString(selection.PrincipleLookup) + "?sf=title");
            using var lookup = new HttpRequestMessage(HttpMethod.Get, index);
            var directory = await transport.Fetch(lookup, IndexLimit, "application/json", cancellation, authorize);
            listed = MarketPublicationSpkDirectory.Read(directory, selection.Number!);
            if (listed is null)
                return new([], 0, PageSize, SearchScope: scope, HasMore: false);
            file = listed.File;
        }

        var address = new Uri(MarketPublicationAddresses.SpkPrincipleFiles + file);
        using var pdf = new HttpRequestMessage(HttpMethod.Get, address);
        var bytes = index is null
            ? await transport.Fetch(pdf, PdfLimit, RegulatorDecisionDocument.PdfMediaType, cancellation, authorize)
            : await transport.FetchFollowing(index, pdf, PdfLimit, RegulatorDecisionDocument.PdfMediaType, cancellation);
        var evidence = MarketPublicationPdf.VerifySpk(selection.Number, address, bytes, cancellation);
        if (listed is not null && !listed.Matches(evidence))
            throw Unverified();
        var row = evidence.Record;
        var matches = selection.Matches(row, request.Filters)
            ? new[] { SpkRecord(row, file, evidence) } : [];
        return new(matches, matches.Length, PageSize, SearchScope: scope, HasMore: false);
    }

    private SearchDocument TspbRecord(MarketPublicationRecord row, Uri index, MarketPublicationKind kind,
        MarketTspbProof? evidence = null)
    {
        var documentKind = kind == MarketPublicationKind.Circular ? "tspb-circular" : "tspb-general-letter";
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = documentKind,
            ["indexUrl"] = index.AbsoluteUri,
            ["proof"] = evidence is null ? IndexProof : evidence.HeaderVerified ? DocumentProof : LinkedProof,
            ["usageTermsUrl"] = MarketPublicationAddresses.TspbTerms
        };
        var state = "metadata";
        if (evidence is { HeaderVerified: false })
        {
            details["attachmentVerification"] = "first-page-no-text";
            state = Partial;
        }
        return new($"{Tspb}:{documentKind}:{row.Number}:{row.IsoDate}", Tspb, row.Title,
            row.Address.AbsoluteUri, MarketPublicationAddresses.TspbPublisher, "", row.Number, row.IsoDate, clock.GetUtcNow(),
            evidence?.Sha256 ?? "", State: state)
        {
            Details = details
        };
    }

    private SearchDocument SpkRecord(MarketPublicationRecord row, string file, MarketSpkProof evidence)
    {
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = "spk-principle-decision",
            ["proof"] = DocumentProof,
            ["portalFileId"] = file,
            ["boardDecisionNumber"] = evidence.BoardNumber,
            ["documentForm"] = evidence.Form,
            ["indexUrl"] = MarketPublicationAddresses.SpkPortal
        };
        if (evidence.BulletinNumber.Length != 0)
            details["bulletinNumber"] = evidence.BulletinNumber;
        return new($"{SpkPrinciple}:{file}:{row.Number}", SpkPrinciple, row.Title, row.Address.AbsoluteUri,
            MarketPublicationAddresses.SpkPublisher, "", row.Number, row.IsoDate, clock.GetUtcNow(), evidence.Sha256)
        {
            Details = details,
            NextAction = BulletinQuery.IsSpkIssue(evidence.BulletinNumber)
                ? ResearchToolHandoff.ForSearch(new(BulletinSources.Spk, evidence.BulletinNumber, 1, new()), "official-bulletin-index")
                : null
        };
    }

    internal static ResearchFailure Changed() => new("source-changed", Message(ResearchMessages.MarketPublicationResponse));
    internal static ResearchFailure Unverified() => new("identity-unverified", Message(ResearchMessages.MarketPublicationIdentity));
    private static string Message(string key) => ResearchMessages.Get(key);
}
