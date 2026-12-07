using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class IndustryPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new IndustryPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Seddk = "seddk";
    internal const string TurkPatent = "turkpatent";
    private const int PageSize = 10;
    private const int LastBulletinToolPage = 10;
    private const int MaxIndexBytes = 2 * 1024 * 1024;
    private const int MaxPdfBytes = 3 * 1024 * 1024;
    private const string HtmlMediaType = "text/html";

    internal static bool Supports(string source) => source is Seddk or TurkPatent;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        var selector = IndustryPublicationQuery.Parse(source, query) ??
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.IndustryPublicationQuery));
        if (filters with { From = null, To = null } != new SearchFilters() ||
            (page != 1 && (selector.Exact || selector.Series.Kind == IndustryPublicationKind.GeographicRegistry)))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.IndustryPublicationFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        var selector = IndustryPublicationQuery.Parse(input.Source, input.Query)!;
        var series = selector.Series;
        if (series.Kind == IndustryPublicationKind.ManualRegistry)
            throw new ResearchFailure(OfficialSourceGuidance.ManualCode, ResearchMessages.Get(ResearchMessages.IndustryPublicationRegistry));
        if (series.Kind == IndustryPublicationKind.Bulletin)
            return await SearchBulletins(input, selector, authorize, cancellation);

        var address = series.Kind == IndustryPublicationKind.GeographicRegistry
            ? IndustryPublicationSeries.GeographicDetail + selector.Number : series.IndexUrl;
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.AcceptLanguage.ParseAdd("tr-TR");
        var bytes = await transport.Fetch(request, MaxIndexBytes, HtmlMediaType, cancellation, authorize);
        if (series.Kind == IndustryPublicationKind.GeographicRegistry)
        {
            var row = TurkPatentGeographicRegistry.Read(bytes, request.RequestUri!, selector.Number!);
            var rows = IndustryPublicationQuery.InDateRange(row, input.Filters) ? new[] { Record(input.Source, series, row) } : [];
            return new(rows, rows.Length, PageSize, SearchScope: "official-geographic-registration-record", HasMore: false);
        }

        var published = SeddkPublicationIndex.Read(bytes, series);
        var selectableFilters = series.Kind == IndustryPublicationKind.SeddkCircular && selector.Exact ? new SearchFilters() : input.Filters;
        var matched = published.Where(row => selector.Matches(row, selectableFilters)).ToArray();
        var page = matched.Skip((input.Page - 1) * PageSize).Take(PageSize).ToArray();
        var (records, verifiedIssue) = await ReadSelected(input, selector, request.RequestUri!, page, cancellation);
        var issue = verifiedIssue;
        var unknownCircularDate = series.Kind == IndustryPublicationKind.SeddkCircular && !selector.Exact &&
            (selector.Date is not null || input.Filters.From is not null || input.Filters.To is not null);
        if (unknownCircularDate)
            issue = ResearchMessages.Get(ResearchMessages.IndustryPublicationIdentity);
        var total = series.Kind == IndustryPublicationKind.SeddkCircular && selector.Exact ? records.Count : matched.Length;
        return new(records, total, PageSize, SearchScope: "seddk-official-publication-series", TotalKnown: !unknownCircularDate,
            HasMore: input.Page * PageSize < matched.Length,
            IncompleteReason: issue);
    }

    private async Task<SearchPage> SearchBulletins(SearchRequest input, IndustryPublicationQuery selector, Action authorize,
        CancellationToken cancellation)
    {
        var address = TurkPatentPublicationIndex.Address(selector, input.Filters, input.Page);
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.AcceptLanguage.ParseAdd("tr-TR");
        var bytes = await transport.Fetch(request, MaxIndexBytes, "application/json", cancellation, authorize);
        var archive = TurkPatentPublicationIndex.Read(bytes, input.Page);
        var matched = archive.Rows.Where(row => selector.Matches(row, input.Filters)).ToArray();
        var (records, issue) = await ReadSelected(input, selector, address, matched, cancellation);
        var allResultsRead = archive.Pages <= 1 && input.Page == 1 && archive.AllRowsVerified;
        if (!allResultsRead && (!selector.Exact || records.Count == 0 || !archive.AllRowsVerified))
            issue ??= string.Format(CultureInfo.CurrentUICulture, ResearchMessages.Get(ResearchMessages.ReturnedPageMatches),
                archive.Rows.Count, records.Count);
        return new(records, records.Count, TurkPatentPublicationIndex.PageSize, SearchScope: "turkpatent-official-bulletin-page",
            TotalKnown: allResultsRead, HasMore: !selector.Exact && input.Page < Math.Min(archive.Pages, LastBulletinToolPage),
            IncompleteReason: issue);
    }

    private async Task<(IReadOnlyList<SearchDocument> Documents, string? Issue)> ReadSelected(SearchRequest input,
        IndustryPublicationQuery selector, Uri index, IndustryPublicationRow[] rows, CancellationToken cancellation)
    {
        var series = selector.Series;
        if (!selector.Exact || rows.Length == 0 || series.Key == "bulten")
            return (rows.Select(row => Record(input.Source, series, row)).ToArray(), null);
        if (rows.Length != 1)
            throw Unverified();
        var selected = rows[0];
        var canOpen = series.Kind is IndustryPublicationKind.SeddkDecision or IndustryPublicationKind.SeddkCircular ||
            series.Kind == IndustryPublicationKind.Bulletin && selected.Series == "cografi-isaret" &&
                selected.FileSize is null or <= MaxPdfBytes;
        if (!canOpen || selected.FileType is null)
            return ([Record(input.Source, series, selected)], null);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, selected.Address);
            var bytes = await transport.FetchFollowing(index, request, MaxPdfBytes, selected.FileType, cancellation);
            var proof = IndustryPublicationDocument.Verify(series.Kind, selected, bytes, cancellation);
            var row = selected with { Date = proof.Date };
            if (series.Kind == IndustryPublicationKind.Bulletin && row.FileSize is null)
                row = row with { FileSize = bytes.LongLength };
            var documents = IndustryPublicationQuery.InDateRange(row, input.Filters) ? new[] { Record(input.Source, series, row, proof) } : [];
            return (documents, proof.HeaderVerified ? null : ResearchMessages.Get(ResearchMessages.IndustryPublicationIdentity));
        }
        catch (ResearchFailure failure) when (failure.Code == "too-large")
        {
            var hasDateFilter = input.Filters.From is not null || input.Filters.To is not null;
            var documents = !hasDateFilter || IndustryPublicationQuery.InDateRange(selected, input.Filters)
                ? new[] { Record(input.Source, series, selected) } : [];
            return (documents, ResearchMessages.Get(ResearchMessages.ResponseTooLarge));
        }
    }

    private SearchDocument Record(string source, IndustryPublicationSeries series, IndustryPublicationRow row,
        IndustryPublicationVerification? verification = null)
    {
        var kind = series.Kind switch
        {
            IndustryPublicationKind.SeddkDecision => "board-decision",
            IndustryPublicationKind.SeddkRegulation => "regulation",
            IndustryPublicationKind.SeddkCircular => "circular",
            IndustryPublicationKind.GeographicRegistry => "geographic-registration",
            _ => "official-bulletin"
        };
        var details = new Dictionary<string, string>
        {
            ["documentType"] = kind,
            ["series"] = row.Series,
            ["indexUrl"] = series.IndexUrl,
            ["proof"] = verification is null ? series.Kind == IndustryPublicationKind.GeographicRegistry
                ? "official-registry-metadata" : "official-index-metadata" : verification.HeaderVerified
                    ? "official-document-verified" : "official-index-linked-document"
        };
        if (row.Date is not null)
            details[series.Kind == IndustryPublicationKind.GeographicRegistry ? "registrationDate" :
                series.Kind == IndustryPublicationKind.Bulletin ? "publicationDate" : "documentDate"] = row.IsoDate;
        if (row.ListedDate is { } listed)
            details["indexListedDate"] = listed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (row.PublicationDateProof is { } dateProof)
            details["publicationDateProof"] = dateProof;
        if (row.FileSize is { } count)
        {
            details["publisherFileBytes"] = count.ToString(CultureInfo.InvariantCulture);
            if (count > MaxPdfBytes)
                details["attachmentVerification"] = "publisher-file-oversize";
        }
        if (row.ApplicationNumber is { } filing)
            details["applicationNumber"] = filing;
        if (row.RecordId is { } recordId)
            details["portalRecordId"] = recordId;
        if (row.Status is { } status)
            details["registrationStatus"] = status;

        var stableNumber = row.RecordId ?? (row.Number.Length > 0 ? row.Number : row.Address.AbsolutePath);
        return new SearchDocument($"{source}:{row.Series}:{stableNumber}:{row.IsoDate}", source, row.Title, row.Address.AbsoluteUri,
            "", "", row.Number, row.IsoDate, clock.GetUtcNow(), verification?.Sha256 ?? "") { Details = details };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.IndustryPublicationResponse));

    internal static ResearchFailure Unverified() =>
        new("identity-unverified", ResearchMessages.Get(ResearchMessages.IndustryPublicationIdentity));
}
