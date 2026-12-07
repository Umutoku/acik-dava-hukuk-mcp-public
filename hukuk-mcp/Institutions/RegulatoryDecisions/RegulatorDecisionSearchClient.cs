using System.Globalization;
using System.Net.Http.Json;

namespace AcikDava.HukukMcp;

internal sealed class RegulatorDecisionSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new RegulatorDecisionSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Btk = "btk";
    internal const string Bddk = "bddk";
    internal const string Epdk = "epdk";
    private const int PageSize = 10;
    private const int HtmlLimit = 2 * 1024 * 1024;
    private const int JsonLimit = 1024 * 1024;
    private const int PdfLimit = 12 * 1024 * 1024;
    private const string Html = "text/html";
    private const string Json = "application/json";

    internal static bool Supports(string source) => source is Btk or Bddk or Epdk;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (filters with { From = null, To = null } != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.RegulatorDecisionFilters));
        if (RegulatorDecisionSelector.Parse(source, query) is null)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.RegulatorDecisionQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        var selector = RegulatorDecisionSelector.Parse(input.Source, input.Query)!;
        using var indexRequest = MakeIndexRequest(input, selector);
        var indexBytes = await transport.Fetch(indexRequest, input.Source == Epdk ? JsonLimit : HtmlLimit,
            input.Source == Epdk ? Json : Html, cancellation, authorize);
        var index = indexRequest.RequestUri!;
        var (rows, incomplete) = input.Source switch
        {
            Btk => (RegulatorCommunicationsIndex.Read(indexBytes, index), false),
            Bddk => (RegulatorBankingIndex.Read(indexBytes, index), false),
            _ => RegulatorEnergyIndex.Read(indexBytes)
        };

        var currentPortalPage = input.Source == Btk;
        var matches = rows.Where(row => selector.Matches(row, input.Filters)).ToArray();
        var selection = currentPortalPage ? matches : matches.Skip((input.Page - 1) * PageSize).Take(PageSize).ToArray();
        var browser = input.Source == Epdk ? RegulatorEnergyIndex.Series : index.AbsoluteUri;
        var status = new SearchPage(selection.Select(row => Record(input.Source, selector.Series, row, browser)).ToArray(),
            matches.Length, PageSize,
            SearchScope: currentPortalPage ? "btk-official-result-page" : "official-regulator-series",
            TotalKnown: !currentPortalPage && !incomplete,
            HasMore: currentPortalPage ? rows.Count == PageSize : input.Page * PageSize < matches.Length,
            IncompleteReason: incomplete ? ResearchMessages.Get(ResearchMessages.RegulatorDecisionResponse) : null);
        if (selector.Number is null || matches.Length == 0 || selection.Length == 0)
            return status;
        if (matches.Length != 1)
            throw new ResearchFailure("identity-unverified", ResearchMessages.Get(ResearchMessages.RegulatorDocumentUnverified));
        var selected = selection[0];
        if (selected.MediaType is not { } media)
            return status with { IncompleteReason = ResearchMessages.Get(ResearchMessages.RegulatorDocumentUnverified) };

        using var documentRequest = new HttpRequestMessage(HttpMethod.Get, selected.Document);
        var file = await transport.FetchFollowing(index, documentRequest, PdfLimit, media, cancellation);
        var verification = RegulatorDecisionDocument.Verify(input.Source, selected, file, cancellation);
        return status with
        {
            Documents = [Record(input.Source, selector.Series, selected, browser, verification)],
            IncompleteReason = verification.HeaderVerified ? status.IncompleteReason :
                ResearchMessages.Get(ResearchMessages.RegulatorDocumentUnverified)
        };
    }

    private static HttpRequestMessage MakeIndexRequest(SearchRequest input, RegulatorDecisionSelector selector) =>
        input.Source switch
        {
            Btk => MakeCommunicationsRequest(input.Page),
            Bddk => new(HttpMethod.Get, selector.Series == RegulatorDecisionSelector.BankingInstitution
                ? RegulatorBankingIndex.Institution : RegulatorBankingIndex.Gazette),
            _ => new(HttpMethod.Post, RegulatorEnergyIndex.Listing)
            {
                Content = JsonContent.Create(new { fId = RegulatorEnergyIndex.TariffSeriesId.ToString(CultureInfo.InvariantCulture) })
            }
        };

    private static HttpRequestMessage MakeCommunicationsRequest(int page)
    {
        var pageQuery = page == 1 ? "" : "?page=" + page.ToString(CultureInfo.InvariantCulture);
        var request = new HttpRequestMessage(HttpMethod.Get, RegulatorCommunicationsIndex.Index + pageQuery);
        request.Headers.AcceptLanguage.ParseAdd("tr-TR");
        return request;
    }

    private SearchDocument Record(string source, string series, RegulatorDecisionRow row, string indexUrl,
        RegulatorDocumentVerification? document = null)
    {
        var details = new Dictionary<string, string>
        {
            ["decisionSeries"] = series,
            ["decisionNumber"] = row.Number,
            ["decisionDate"] = row.IsoDate,
            ["indexUrl"] = indexUrl,
            ["proof"] = document is null ? "official-index-metadata" :
                document.HeaderVerified ? "official-document-verified" : "official-index-linked-document"
        };
        if (document is { HeaderVerified: false })
            details["attachmentVerification"] = "first-page-no-text";
        if (row.PublishedOn is { } date)
            details["publicationDate"] = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (row.Unit is { Length: > 0 } unit)
            details["unit"] = unit;
        if (row.GazetteIssue is { } issue)
            details["gazetteIssue"] = issue;
        if (source == Epdk)
            details["sector"] = "electricity";

        return new SearchDocument($"{source}:{series}:{row.Number}:{row.IsoDate}", source, row.Title, row.Document.AbsoluteUri,
            "", "", row.Number, row.IsoDate, clock.GetUtcNow(), document?.Sha256 ?? "") { Details = details };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.RegulatorDecisionResponse));
}
