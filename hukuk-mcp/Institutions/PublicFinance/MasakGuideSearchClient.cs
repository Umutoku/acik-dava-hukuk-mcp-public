using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed class MasakGuideSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new MasakGuideSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        static (source, query, _, filters) => Validate(source, query, filters),
        Cache: SearchCacheFilters.All);

    internal const string Source = "masak";
    internal const string Scope = "official-masak-guide-catalog";
    private const int PageSize = 1;
    private const int PdfLimit = 16 * 1024 * 1024;
    private const string PdfMediaType = "application/pdf";

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (query.Length is < 3 or > 120 || !query.Any(char.IsLetterOrDigit))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.MasakGuideQuery));
        if (filters with { From = null, To = null } != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.MasakGuideFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        var matches = MasakGuideCatalogue.Find(request.Query, request.Filters);
        var index = request.Page - 1;
        if (index < 0 || index >= matches.Length)
            return new([], matches.Length, PageSize, SearchScope: Scope, HasMore: false);

        var guide = matches[index];
        using var message = new HttpRequestMessage(HttpMethod.Get, guide.PdfUrl);
        var bytes = await transport.Fetch(message, PdfLimit, PdfMediaType, token, authorize);
        var pages = MasakGuidePdf.Verify(bytes, guide, token);
        var date = guide.IsoDate;
        var document = new SearchDocument($"{Source}:{guide.Id}:{guide.Version}", Source, guide.Title,
            guide.PdfUrl, "", "", "", date, clock.GetUtcNow(), MasakGuidePdf.Hash(bytes))
        {
            Details = new Dictionary<string, string>
            {
                ["documentKind"] = "published-sector-guide",
                ["documentNumber"] = guide.DocumentNumber,
                ["sector"] = guide.Sector,
                ["versionLabel"] = guide.Version,
                ["versionDate"] = date,
                ["pageCount"] = pages.ToString(CultureInfo.InvariantCulture),
                ["coverPdfPage"] = "1",
                ["versionPdfPage"] = "2",
                ["catalogUrl"] = MasakGuideCatalogue.Portal,
                ["versionScope"] = "catalogued-version"
            }
        };
        return new([document], matches.Length, PageSize, SearchScope: Scope, HasMore: index + 1 < matches.Length);
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.MasakGuideResponse));
}
