using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class CloutSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new CloutSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "uncitral-clout";
    private const string Html = "text/html";
    private const int MaximumBytes = 2 * 1024 * 1024;

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.CloutFilters));
        if (CloutLegislativeGuideIndex.Docket(query) is null)
            ParseQuery(query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        if (CloutLegislativeGuideIndex.Docket(request.Query) is { } docket)
            return await SearchGuide(docket, authorize, cancellation);
        var (instrument, number) = ParseQuery(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, instrument.Address);
        var bytes = await transport.Fetch(message, MaximumBytes, Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var retrievedAt = clock.GetUtcNow();
        var document = instrument.Code == CloutGuaranteeIndex.Code
            ? CloutGuaranteeIndex.Read(bytes, instrument, number, retrievedAt)
            : CloutInstrumentIndex.Read(bytes, instrument, number, retrievedAt);
        return document is null
            ? new([], 0, 1, SearchScope: instrument.Scope)
            : new([document], 1, 1, SearchScope: instrument.Scope);
    }

    private async Task<SearchPage> SearchGuide(string docket, Action authorize, CancellationToken cancellation)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, CloutLegislativeGuideIndex.Address);
        var bytes = await transport.Fetch(message, MaximumBytes, Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var result = CloutLegislativeGuideIndex.Read(bytes, docket, clock.GetUtcNow());
        return new(result is null ? [] : [result], result is null ? 0 : 1, 1,
            SearchScope: CloutLegislativeGuideIndex.Scope, HasMore: false);
    }

    private static (CloutInstrument Instrument, string Number) ParseQuery(string query)
    {
        var match = CaseQuery().Match(query);
        var code = match.Groups["code"];
        var instrument = code.Success ? CloutInstrument.Find(code.Value) : CloutInstrument.Cisg;
        return match.Success && instrument is not null
            ? (instrument, match.Groups["number"].Value)
            : throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.CloutQuery));
    }

    [GeneratedRegex(@"\A(?:(?<code>[A-Z]{2,6}):)?(?<number>[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CaseQuery();
}
