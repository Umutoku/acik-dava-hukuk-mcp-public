using System.Globalization;
using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal sealed class PaymentLegislationClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        static source => source == Source,
        static (services, request, authorize, cancellation) =>
            new PaymentLegislationClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "tcmb-payments";
    internal const string TcMbDirectory = "https://www.tcmb.gov.tr/wps/wcm/connect/TR/TCMB%2BTR/Main%2BMenu/Banka%2BHakkinda/Mevzuat/Odeme%2BSistemleri/";
    private const int MaximumDocumentBytes = 12 * 1024 * 1024;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (source != Source)
            return;

        if (page != 1 || filters.IssueNumber is < 1 or > 999999 ||
            filters with { From = null, To = null, IssueNumber = null } != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.PaymentLegislationFilters));

        if (!SearchRequest.IsPublicQuery(query) || query.Length < 3 || !query.Any(char.IsLetterOrDigit))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.PaymentLegislationQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var matches = PaymentLegislationCatalog.Find(input);
        if (matches.Length != 1)
            return new(matches.Select(item => Record(item)).ToArray(), matches.Length, PaymentLegislationCatalog.Items.Count,
                SearchScope: "tcmb-payment-selected-catalog");

        var selected = matches[0];
        using var request = new HttpRequestMessage(HttpMethod.Get, selected.Address);
        var bytes = await transport.Fetch(request, MaximumDocumentBytes, selected.MediaType, token, authorize);
        PaymentLegislationEvidence.Verify(selected, bytes, token);
        return new([Record(selected, Convert.ToHexStringLower(SHA256.HashData(bytes)))], 1, 1,
            SearchScope: "tcmb-payment-official-document");
    }

    private SearchDocument Record(PaymentLegislationItem item, string? hash = null)
    {
        var published = item.PublishedOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var details = new Dictionary<string, string>
        {
            ["publicationDate"] = published,
            ["gazetteIssue"] = item.Issue.ToString(CultureInfo.InvariantCulture),
            ["lawNumber"] = PaymentLegislationCatalog.LawNumber,
            ["editionKind"] = item.EditionKind,
            ["documentKind"] = item.DocumentKind,
            ["tcmbDirectory"] = TcMbDirectory,
            ["proof"] = hash is null ? "catalog" : "official-source-verified"
        };
        if (item.AmendsIssue is { } issue)
            details["amendsGazetteIssue"] = issue.ToString(CultureInfo.InvariantCulture);

        return new SearchDocument(Source + ":" + item.Key, Source, item.Title, item.Address, "",
            item.IsLaw ? PaymentLegislationCatalog.LawNumber : "", "", published, clock.GetUtcNow(), hash ?? "")
        {
            LegislationType = item.IsLaw ? "kanun" : "kurum-yonetmeligi",
            Details = details
        };
    }
}
