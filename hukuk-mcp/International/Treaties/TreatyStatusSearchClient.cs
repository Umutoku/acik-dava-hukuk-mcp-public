using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class TreatyStatusSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new TreatyStatusSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string HcchSource = "hcch-status";
    internal const string UnSource = "un-treaties";
    internal const string IloRegistrationSource = "ilo-unts";
    internal const string IloTurkeyMinistrySource = "ilo-tr-ministry";
    private const int MaxBytes = 2 * 1024 * 1024;
    private const string Html = "text/html";

    internal static bool Supports(string? source) =>
        source is HcchSource or UnSource or IloRegistrationSource or IloTurkeyMinistrySource;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.TreatyStatusFilters));
        Parse(source, query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var locator = Parse(request.Source, request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, locator.Address);
        var bytes = await transport.Fetch(message, MaxBytes, Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var timestamp = clock.GetUtcNow();
        var document = request.Source switch
        {
            HcchSource => HcchStatusRecords.Read(bytes, locator, timestamp),
            IloRegistrationSource => IloUnTreatyRecords.Read(bytes, locator, timestamp),
            IloTurkeyMinistrySource => IloTurkeyMinistryRecords.Read(bytes, locator, timestamp),
            _ => UnTreatyStatusRecords.Read(bytes, locator, timestamp)
        };
        var scope = request.Source switch
        {
            IloRegistrationSource => IloUnTreatyRecords.SearchScope(locator.IloAction),
            IloTurkeyMinistrySource => IloTurkeyMinistryRecords.Scope,
            _ => TreatyStatusRecords.Scope
        };
        return document is null
            ? new([], 0, 1, SearchScope: scope)
            : new([document], 1, 1, SearchScope: scope);
    }

    private static TreatyStatusLocator Parse(string source, string query)
    {
        if (source == IloTurkeyMinistrySource)
            return IloTurkeyMinistryRecords.ValidIdentity(query)
                ? IloTurkeyMinistryRecords.Locate(source, query)
                : throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.IloTurkeyMinistryQuery));
        if (source == IloRegistrationSource)
            return IloUnTreatyRecords.Locate(source, query) ?? throw new ResearchFailure("invalid-query",
                ResearchMessages.Get(ResearchMessages.IloUnTreatyQuery));
        if (query.Split('|', StringSplitOptions.TrimEntries) is not [var identity, var country] ||
            !Country().IsMatch(country))
            throw Invalid();
        if (source == HcchSource && HcchId().IsMatch(identity))
            return new(source, identity, country, HcchStatusRecords.Address(identity));
        if (source == UnSource && UnTreatyStatusRecords.Lookup(identity.ToUpperInvariant()) is { } instrument)
            return new(source, instrument.Identity, country, instrument.Address);
        throw Invalid();
    }

    private static ResearchFailure Invalid() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.TreatyStatusQuery));

    [GeneratedRegex(@"\A[1-9][0-9]{0,3}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HcchId();

    [GeneratedRegex(@"\A[\p{L}][\p{L} .,'’()\-]{1,79}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Country();
}
