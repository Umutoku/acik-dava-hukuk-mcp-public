namespace AcikDava.HukukMcp;

internal sealed class EuropeanPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EuropeanPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string LegislationSource = "eu-legislation-text";
    internal const string TedSource = "ted-notices";
    internal const string Publisher = "Publications Office of the European Union";

    internal static bool Supports(string source) => source is LegislationSource or TedSource;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;

        var allowed = source == TedSource ? new SearchFilters(From: filters.From, To: filters.To) : new SearchFilters();
        if (filters != allowed || source == LegislationSource && page != 1)
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EuropeanPublicationFilters));

        if (source == LegislationSource)
            _ = CellarLegalPublication.ParseQuery(query);
        else
            _ = TedPublicationSearch.ParseQuery(query, filters);
    }

    internal Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation) =>
        request.Source == LegislationSource
            ? CellarLegalPublication.Search(transport, clock, request, authorize, cancellation)
            : TedPublicationSearch.Search(transport, clock, request, authorize, cancellation);

    internal static ResearchFailure InvalidQuery() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.EuropeanPublicationQuery));

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.EuropeanPublicationResponse));

    internal static ResearchFailure DifferentIdentity() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.EuropeanPublicationIdentity));
}
