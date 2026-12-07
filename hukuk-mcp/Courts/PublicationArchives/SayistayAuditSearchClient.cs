using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class SayistayAuditSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new SayistayAuditSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        static (source, query, _, filters) => Validate(source, query, filters),
        Cache: SearchCacheFilters.All,
        ValidateSharedFilters: true);

    internal const string Source = "sayistay-audit";
    internal const string Central = "genel-butce";
    internal const string Municipality = "belediye";
    internal const string Origin = "https://www.sayistay.gov.tr";
    internal const string CentralPath = "/reports/category/6-genel-butce-kapsamindaki-kamu-idareleri";
    internal const string MunicipalityPath = "/reports/category/31-belediyeler---bagli-idareler";
    internal const string Scope = "official-audit-report";
    private const string Html = "text/html";
    private const string Pdf = "application/pdf";
    private const int HtmlLimit = 2 * 1024 * 1024;
    private const int PdfLimit = 20 * 1024 * 1024;
    private static readonly TimeSpan ReportRequestTimeout = TimeSpan.FromSeconds(55);

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, SearchFilters filters)
    {
        if (!Supports(source))
        {
            if (filters.AuditCategory is not null || filters.AuditYear is not null)
                throw Failure("unsupported-filter", ResearchMessages.AuditSearchFilters);
            return;
        }

        if (filters with { AuditCategory = null, AuditYear = null } != new SearchFilters() ||
            filters.AuditCategory is not (Central or Municipality) ||
            filters.AuditYear is null or < 2012 or > 2200)
            throw Failure("invalid-query", ResearchMessages.AuditSearchFilters);
        if (query.Length is < 3 or > 120 || !query.Any(char.IsLetter))
            throw Failure("invalid-query", ResearchMessages.AuditSearchQuery);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        var year = request.Filters.AuditYear!.Value;
        var category = request.Filters.AuditCategory!;
        var path = category == Central ? CentralPath : MunicipalityPath;
        var address = Origin + path + "?searchText=" + Uri.EscapeDataString(request.Query) +
            "&yil=" + year.ToString(CultureInfo.InvariantCulture) + "&page=" + request.Page.ToString(CultureInfo.InvariantCulture);
        using var listRequest = new HttpRequestMessage(HttpMethod.Get, address);
        var list = await transport.Fetch(listRequest, HtmlLimit, Html, token, authorize);
        var listing = SayistayAuditPortal.ParseList(list, path, year, request.Page);
        var now = clock.GetUtcNow();
        var rows = listing.Rows;
        if (rows.Count != 1 || listing.HasMore || !InstitutionMatches(rows[0].Institution, request.Query))
            return new(rows.Select(row => row.ToDocument(category, year, now)).ToArray(), rows.Count,
                SayistayAuditPortal.PageSize, SearchScope: Scope, TotalKnown: request.Page == 1 && !listing.HasMore,
                HasMore: listing.HasMore);

        var report = rows[0];
        Uri? pdfAddress = null;
        try
        {
            using var reportRequest = new HttpRequestMessage(HttpMethod.Get, report.Page);
            var reportHtml = await transport.FetchFollowing(listRequest.RequestUri!, reportRequest, HtmlLimit, Html, token,
                requestTimeout: ReportRequestTimeout);
            pdfAddress = SayistayAuditPortal.FindPdf(reportHtml, report);
            using var pdfRequest = new HttpRequestMessage(HttpMethod.Get, pdfAddress);
            pdfRequest.Headers.Accept.ParseAdd(Pdf);
            var pdf = await transport.FetchFollowing(report.Page, pdfRequest, PdfLimit, Pdf, token,
                requestTimeout: ReportRequestTimeout);
            var verified = SayistayAuditPdf.Read(pdf, report, year, token);
            return Single(report.ToDocument(category, year, now, verified, pdfAddress),
                verified.Partial ? ResearchMessages.Get(ResearchMessages.AuditPdfPartial) : null);
        }
        catch (ResearchFailure failure)
        {
            return Single(report.ToDocument(category, year, now, pdf: pdfAddress, unavailable: failure),
                ResearchMessages.Get(ResearchMessages.AuditPdfUnavailable));
        }

        SearchPage Single(SearchDocument document, string? partial) => new([document], 1, SayistayAuditPortal.PageSize,
            SearchScope: Scope, TotalKnown: request.Page == 1, HasMore: false, IncompleteReason: partial);
    }

    internal static ResearchFailure Changed() => Failure("source-changed", ResearchMessages.AuditSearchResponse);

    private static bool InstitutionMatches(string institution, string query) =>
        SearchText.FoldTurkish(institution).Contains(SearchText.FoldTurkish(SayistayAuditPortal.Compact(query)),
            StringComparison.Ordinal);

    private static ResearchFailure Failure(string code, string message) => new(code, ResearchMessages.Get(message));
}
