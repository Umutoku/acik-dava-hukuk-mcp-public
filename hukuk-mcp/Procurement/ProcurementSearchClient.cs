using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class ProcurementSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource SearchRegistration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new ProcurementSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All,
        ValidateSharedFilters: true,
        AcceptStructuredQuery: static (source, query) => source == ProcurementSources.TenderDetail &&
            query is not null && LegacyTenderLocator.Parse(query) is not null);

    private const string InvalidQuery = "invalid-query";
    private const string UnsupportedFilter = "unsupported-filter";

    internal static bool Supports(string source) =>
        source is ProcurementSources.Decisions or ProcurementSources.Tenders or ProcurementSources.TenderDetail or
            ProcurementSources.Bulletin or ProcurementSources.MebNotice or IneboluSaleArchiveClient.Source or KocaeliSaleArchiveClient.Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var isBulletin = source == ProcurementSources.Bulletin;
        if (!isBulletin && (filters.ProcurementType is not null || filters.Ikn is not null) ||
            Supports(source) && (page != 1 && source != KocaeliSaleArchiveClient.Source ||
                filters with { ProcurementType = null, Ikn = null } != new SearchFilters()))
        {
            throw new ResearchFailure(UnsupportedFilter, ResearchMessages.Get(ResearchMessages.ProcurementFilter));
        }
        if (!Supports(source))
            return;
        var valid = source switch
        {
            ProcurementSources.Decisions => DecisionNumber().IsMatch(query) || EGovernmentBoardClient.Decision(query) is not null,
            ProcurementSources.Tenders => RegistrationNumber().IsMatch(query) || EGovernmentTenderClient.Registration(query) is not null,
            ProcurementSources.TenderDetail => LegacyTenderLocator.Parse(query) is not null,
            ProcurementSources.MebNotice => MebDirectProcurementClient.IsRegistration(query),
            IneboluSaleArchiveClient.Source => IneboluSaleArchiveClient.Locator(query) is not null,
            KocaeliSaleArchiveClient.Source => KocaeliSaleArchiveClient.Locator(query) is not null,
            _ => SearchRequest.TryDate(query, out _) && BulletinType.Read(filters.ProcurementType) is not null &&
                (filters.Ikn is null || RegistrationNumber().IsMatch(filters.Ikn))
        };
        if (!valid)
            throw new ResearchFailure(InvalidQuery, ResearchMessages.Get(source switch
            {
                ProcurementSources.Tenders => ResearchMessages.ProcurementTenderQuery,
                ProcurementSources.TenderDetail => ResearchMessages.LegacyTenderQuery,
                ProcurementSources.MebNotice => ResearchMessages.MebDirectProcurementQuery,
                IneboluSaleArchiveClient.Source => ResearchMessages.IneboluSaleQuery,
                KocaeliSaleArchiveClient.Source => ResearchMessages.KocaeliSaleQuery,
                _ => ResearchMessages.ProcurementQuery
            }));
    }

    internal Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token) => input.Source switch
    {
        ProcurementSources.Bulletin => new BulletinArchiveClient(transport, clock).Search(input, authorize, token),
        ProcurementSources.Decisions when EGovernmentBoardClient.Decision(input.Query) is { } decision =>
            new EGovernmentBoardClient(transport, clock).Search(decision, authorize, token),
        ProcurementSources.Decisions => new ProcurementPortalClient(transport, clock).FindBoard(input, authorize, token),
        ProcurementSources.TenderDetail => new LegacyTenderDetailClient(transport, clock).Search(input, authorize, token),
        ProcurementSources.MebNotice => new MebDirectProcurementClient(transport, clock).Search(input, authorize, token),
        IneboluSaleArchiveClient.Source => new IneboluSaleArchiveClient(transport, clock).Search(input, authorize, token),
        KocaeliSaleArchiveClient.Source => new KocaeliSaleArchiveClient(transport, clock).Search(input, authorize, token),
        ProcurementSources.Tenders when EGovernmentTenderClient.Registration(input.Query) is { } registration =>
            new EGovernmentTenderClient(transport, clock).Search(input.Source, registration, authorize, token),
        _ => new ProcurementPortalClient(transport, clock).FindTender(input, authorize, token)
    };

    [GeneratedRegex(@"\A20[0-9]{2}/[A-Z]{2}(?:\.[A-Z]{1,4})?-[1-9][0-9]{0,6}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex DecisionNumber();

    [GeneratedRegex(@"\A20[0-9]{2}/[1-9][0-9]{0,8}\z", RegexOptions.CultureInvariant)]
    internal static partial Regex RegistrationNumber();
}

internal sealed record BulletinType(string Code, string FileTag, string Label)
{
    internal static BulletinType? Read(string? value) => value switch
    {
        "mal" => new("1", "MAL", ResearchMessages.Get(ResearchMessages.ProcurementGoods)),
        "yapim" => new("2", "YAPIM", ResearchMessages.Get(ResearchMessages.ProcurementWorks)),
        "hizmet" => new("3", "HIZMET", ResearchMessages.Get(ResearchMessages.ProcurementServices)),
        "danismanlik" => new("4", "DANISMANLIK", ResearchMessages.Get(ResearchMessages.ProcurementConsulting)),
        _ => null
    };
}
