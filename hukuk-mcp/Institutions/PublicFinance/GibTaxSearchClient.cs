using System.Security.Cryptography;

namespace AcikDava.HukukMcp;

internal sealed class GibTaxSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new GibTaxSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All,
        AcceptsLawNumber: true);

    internal const string Source = "gib";
    internal const string Scope = "gib-selected-official-publications";
    private const int PageSize = 1;
    private const int MaximumJsonBytes = 1024 * 1024;
    private const int MaximumPdfBytes = 12 * 1024 * 1024;

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page is < 1 or > 10 ||
            filters with { From = null, To = null, LawNumber = null } != new SearchFilters() ||
            filters.LawNumber is { } law && (law.Length is < 1 or > 6 || !law.All(char.IsAsciiDigit) || law[0] == '0'))
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.GibTaxFilters));
        if (query.Length is < 2 or > 120 || !query.Any(char.IsLetterOrDigit))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.GibTaxQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var selections = GibTaxCatalogue.Find(input);
        var slot = input.Page - 1;
        if (slot < 0 || slot >= selections.Length)
            return new([], selections.Length, PageSize, SearchScope: Scope, HasMore: false);

        var selected = selections[slot];
        var law = selected.Kind == GibTaxCatalogue.Legislation;
        using var request = new HttpRequestMessage(HttpMethod.Get, selected.RetrievalAddress);
        var bytes = await transport.Fetch(request, law ? MaximumPdfBytes : MaximumJsonBytes,
            law ? "application/pdf" : "application/json", token, authorize);
        var evidence = GibTaxPublishedText.Read(selected, bytes, token);
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = selected.Kind,
            ["documentNumber"] = selected.Number,
            ["documentDate"] = selected.IsoDate,
            ["lawNumber"] = selected.LawNumber,
            ["lawTitle"] = selected.LawTitle,
            ["taxType"] = selected.TaxType,
            ["scope"] = "selected-official-publication",
            ["catalogUrl"] = GibTaxCatalogue.BrowserSearch
        };
        if (selected.GazetteNumber is not null)
            details["gazetteNumber"] = selected.GazetteNumber;
        var row = new SearchDocument($"{Source}:{selected.Key}", Source, evidence.Title, selected.Address,
            "", selected.LawNumber, selected.Number, selected.IsoDate, clock.GetUtcNow(),
            Convert.ToHexStringLower(SHA256.HashData(bytes)), evidence.Preview, "excerpt")
        {
            Details = details,
            LegislationType = law ? GibTaxCatalogue.Legislation : null
        };
        return new([row], selections.Length, PageSize, SearchScope: Scope, HasMore: slot + 1 < selections.Length);
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.GibTaxResponse));
}
