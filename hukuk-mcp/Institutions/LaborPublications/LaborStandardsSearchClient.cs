using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class LaborStandardsSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new LaborStandardsSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Sgk = "sgk";
    internal const string Iskur = "iskur";
    internal const string Kgk = "kgk";
    private const int IndexLimit = 2 * 1024 * 1024;
    private const int SgkDirectoryLimit = 8 * 1024 * 1024;
    private const int DocumentLimit = 8 * 1024 * 1024;
    private const int PageSize = 10;
    private const string DocumentVerified = "official-document-verified";
    private const string LinkedDocument = "official-index-linked-document";
    private const string DirectoryMetadata = "official-index-metadata";
    private const string CatalogueMetadata = "official-selected-catalogue";

    internal static bool Supports(string source) => source is Sgk or Iskur or Kgk;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var parsed = LaborPublicationQuery.Parse(source, query);
        if (parsed is null)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.LaborPublicationQuery));
        if (filters with { From = null, To = null } != new SearchFilters() ||
            (source != Sgk || parsed.Directory) && (filters.From is not null || filters.To is not null) ||
            (source == Sgk && !parsed.Directory || parsed.Archive) && page != 1)
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.LaborPublicationFilters));
    }

    internal Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        var query = LaborPublicationQuery.Parse(input.Source, input.Query)!;
        return input.Source switch
        {
            Sgk when query.Directory => ReadSgkDirectory(input, query, authorize, cancellation),
            Sgk => ReadSelected(input, query, LaborPublicationAddresses.SgkSelected, authorize, cancellation),
            Iskur when query.Archive => ReadSelected(input, query, LaborPublicationAddresses.IskurArchive, authorize, cancellation),
            Iskur => ReadIskur(input, query, authorize, cancellation),
            Kgk => ReadKgk(input, query, authorize, cancellation),
            _ => throw Changed()
        };
    }

    private async Task<SearchPage> ReadSgkDirectory(SearchRequest input, LaborPublicationQuery query, Action authorize,
        CancellationToken cancellation)
    {
        var index = new Uri(LaborPublicationAddresses.SgkIndex);
        using var request = new HttpRequestMessage(HttpMethod.Get, index);
        var bytes = await transport.Fetch(request, SgkDirectoryLimit, LaborPublication.Html, cancellation, authorize);
        var rows = SgkCircularDirectory.Read(index, bytes).Where(query.Matches).ToArray();
        return Page(input, SgkCircularDirectory.Scope, rows);
    }

    private async Task<SearchPage> ReadSelected(SearchRequest input, LaborPublicationQuery query,
        IReadOnlyList<LaborPublication> selected, Action authorize, CancellationToken cancellation)
    {
        var rows = selected.Where(query.Matches).Where(row => InDateRange(row, input.Filters)).ToArray();
        var scope = input.Source == Sgk ? "sgk-selected-circulars" : "iskur-selected-archive";
        if (input.Source == Sgk && !query.Browse && rows is [var exact])
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, exact.Address);
            var bytes = await transport.Fetch(request, DocumentLimit, exact.Media!, cancellation, authorize);
            return VerifiedPage(input.Source, scope, exact, bytes, cancellation);
        }

        if (input.Source == Iskur && rows is [var edition] && query.Value == edition.Number)
            return await ReadIskurArchive(scope, edition, authorize, cancellation);

        return new(rows.Select(row => Record(input.Source, row, proof: CatalogueMetadata)).ToArray(), rows.Length, PageSize,
            SearchScope: scope, TotalKnown: false, HasMore: false,
            IncompleteReason: ResearchMessages.Get(ResearchMessages.LaborPublicationScope));
    }

    private async Task<SearchPage> ReadIskurArchive(string scope, LaborPublication edition, Action authorize,
        CancellationToken cancellation)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, edition.Address);
            request.Headers.Accept.ParseAdd(IskurArchiveDocument.Media);
            var archive = await transport.Fetch(request, IskurArchiveDocument.ArchiveLimit, IskurArchiveDocument.Media,
                cancellation, authorize, requestTimeout: IskurArchiveDocument.Timeout);
            var pdf = await IskurArchiveDocument.ReadPdf(archive, cancellation);
            return VerifiedPage(Iskur, scope, edition, pdf, cancellation, LaborPublication.Pdf);
        }
        catch (ResearchFailure failure)
        {
            var row = Record(Iskur, edition, proof: CatalogueMetadata);
            var details = new Dictionary<string, string>(row.Details!)
            {
                ["documentVerificationError"] = failure.Code
            };
            if (failure.RetryAt is { } retryAt)
                details["documentRetryAt"] = retryAt.ToString("O", CultureInfo.InvariantCulture);
            return new([row with { Details = details }], 1, PageSize, SearchScope: scope, TotalKnown: false,
                HasMore: false, IncompleteReason: failure.Message);
        }
    }

    private async Task<SearchPage> ReadIskur(SearchRequest input, LaborPublicationQuery query, Action authorize,
        CancellationToken cancellation)
    {
        var index = new Uri(LaborPublicationAddresses.IskurIndex);
        using var request = new HttpRequestMessage(HttpMethod.Get, index);
        var bytes = await transport.Fetch(request, IndexLimit, LaborPublication.Html, cancellation, authorize);
        var matches = IskurPublicationIndex.Read(index, bytes).Where(query.Matches).ToArray();
        return await DirectoryResult(input, query, "iskur-official-active-labor-index", index, matches, cancellation);
    }

    private async Task<SearchPage> ReadKgk(SearchRequest input, LaborPublicationQuery query, Action authorize,
        CancellationToken cancellation)
    {
        var index = new Uri(LaborPublicationAddresses.KgkIndex);
        using var request = new HttpRequestMessage(HttpMethod.Get, index);
        var bytes = await transport.Fetch(request, IndexLimit, LaborPublication.Html, cancellation, authorize);
        var versions = KgkStandardIndex.Versions(index, bytes);
        if (query.Browse && query.VersionYear is null)
            return Page(input, "kgk-official-standard-sets", versions);
        var year = query.VersionYear ?? versions[0].VersionYear;
        if (versions.SingleOrDefault(row => row.VersionYear == year) is not { } version)
            return Page(input, "kgk-official-standard-set", []);

        using var setRequest = new HttpRequestMessage(HttpMethod.Get, version.Address);
        var setBytes = await transport.FetchFollowing(index, setRequest, IndexLimit, LaborPublication.Html, cancellation);
        var matches = KgkStandardIndex.ReadSet(version, setBytes).Where(query.Matches).ToArray();
        return await DirectoryResult(input, query, "kgk-official-standard-set", version.Address, matches, cancellation);
    }

    private async Task<SearchPage> DirectoryResult(SearchRequest input, LaborPublicationQuery query, string scope, Uri index,
        LaborPublication[] rows, CancellationToken cancellation)
    {
        if (query.Browse || input.Page != 1 || rows is not [var exact] || exact.Media is not { } media)
            return Page(input, scope, rows);

        using var request = new HttpRequestMessage(HttpMethod.Get, exact.Address);
        var bytes = await transport.FetchFollowing(index, request, DocumentLimit, media, cancellation);
        return VerifiedPage(input.Source, scope, exact, bytes, cancellation);
    }

    private SearchPage VerifiedPage(string source, string scope, LaborPublication exact, byte[] bytes,
        CancellationToken cancellation, string? documentMedia = null)
    {
        var evidence = LaborPublicationEvidence.Verify(source, exact, bytes, cancellation, documentMedia);
        return new([Record(source, exact, evidence, evidence.Verified ? DocumentVerified : LinkedDocument)], 1, PageSize,
            SearchScope: scope, HasMore: false, IncompleteReason: evidence.Verified ? null :
                ResearchMessages.Get(ResearchMessages.LaborPublicationResponse));
    }

    private SearchPage Page(SearchRequest input, string scope, LaborPublication[] rows) =>
        new(rows.Skip((input.Page - 1) * PageSize).Take(PageSize).Select(row => Record(input.Source, row)).ToArray(),
            rows.Length, PageSize, SearchScope: scope, HasMore: input.Page * PageSize < rows.Length);

    private SearchDocument Record(string source, LaborPublication row, LaborPublicationEvidence? evidence = null,
        string proof = DirectoryMetadata)
    {
        var date = evidence?.DocumentDate ?? row.DocumentDate;
        var versionAsOf = evidence?.VersionAsOf ?? row.VersionAsOf;
        var number = evidence?.Number ?? row.Number;
        var details = new Dictionary<string, string>
        {
            ["documentType"] = row.Kind,
            ["proof"] = proof
        };
        if (row.Index is { } origin) details["indexUrl"] = origin.AbsoluteUri;
        if (row.Address == IskurArchiveDocument.Address) details["archiveEntryPath"] = IskurArchiveDocument.EntryPath;
        if (row.VersionYear is { } year) details["versionYear"] = year.ToString(CultureInfo.InvariantCulture);
        AddDate(details, "documentDate", date);
        AddDate(details, "versionAsOf", versionAsOf);
        AddDate(details, "accountingPeriodFrom", row.PeriodFrom);
        AddDate(details, "accountingPeriodTo", row.PeriodTo);
        AddPublicationEvidence(details, row, evidence);
        if (versionAsOf is not null) details["versionType"] = LaborPublication.ManagementApproval;

        return new SearchDocument($"{source}:{row.Kind}:{row.VersionYear}:{row.Key}", source, row.Title, row.Address.AbsoluteUri,
            "", "", number, LaborPublication.IsoDate(date), clock.GetUtcNow(), evidence?.Sha256 ?? "") { Details = details };
    }

    private static void AddPublicationEvidence(Dictionary<string, string> details, LaborPublication row, LaborPublicationEvidence? evidence)
    {
        AddDate(details, "gazettePublishedOn", evidence?.GazettePublishedOn ?? row.GazettePublishedOn);
        AddDate(details, "amendmentApplicablePeriodFrom", evidence?.AmendmentApplicablePeriodFrom);
        if ((evidence?.GazetteIssue ?? row.GazetteIssue) is { Length: > 0 } gazetteIssue) details["gazetteIssue"] = gazetteIssue;
        if (row.Kind == LaborPublication.RegulationExcerpt) details["excerptArticle"] = "28";
        if (evidence?.AmendmentDecisionNumber is { Length: > 0 } amendmentNumber) details["amendmentDecisionNumber"] = amendmentNumber;
        AddDate(details, "amendmentDecisionDate", evidence?.AmendmentDecisionDate);
        if (evidence?.ApprovalNumber is { Length: > 0 } approval) details["versionApprovalNumber"] = approval;
        if (evidence is { Verified: true, PageCount: { } pages })
            details["pageCount"] = pages.ToString(CultureInfo.InvariantCulture);
        if (evidence?.AttachmentVerification is { } attachment)
            details["attachmentVerification"] = attachment;
    }

    private static void AddDate(Dictionary<string, string> details, string key, DateOnly? date)
    {
        if (date.HasValue)
            details[key] = LaborPublication.IsoDate(date);
    }

    private static bool InDateRange(LaborPublication row, SearchFilters filters)
    {
        var hasStart = SearchRequest.TryDate(filters.From, out var start);
        var hasEnd = SearchRequest.TryDate(filters.To, out var end);
        return row.DocumentDate is { } day ? (!hasStart || day >= start) && (!hasEnd || day <= end) : !hasStart && !hasEnd;
    }

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.LaborPublicationResponse));
    internal static ResearchFailure Unverified() => new("identity-unverified", ResearchMessages.Get(ResearchMessages.LaborPublicationResponse));
}
