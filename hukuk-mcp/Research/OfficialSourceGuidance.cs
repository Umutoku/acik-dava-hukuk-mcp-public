using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed class OfficialSourceGuidance(IEnumerable<OfficialSource> sources)
{
    internal const string ManualCode = "manual-source";
    private const string BrowserLink = "browser-link";
    private const string CatalogOnly = "catalog-only";
    private const string Kap = "kap";
    private const string Mkk = "mkk";
    private const string BorsaIstanbul = "borsa-istanbul";
    private const string ThesisCatalogue = "yok-thesis";
    private const string ElectronicSales = "uyap-esatis";
    internal const string Normlex = "ilo";
    private const string WipoLex = "wipo-lex";
    private const string CongressBills = "congress-bills";
    private const string NormlexHelp = "https://www.ilo.org/normlex/";
    internal const string NormlexRatifications = "https://normlex.ilo.org/dyn/nrmlx_en/f?p=NORMLEXPUB%3A11200%3A0%3A%3ANO%3A%3AP11200_INSTRUMENT_SORT%2CP11200_COUNTRY_ID%3A2%2C102893";
    internal const string NormlexCountryComments = "https://normlex.ilo.org/dyn/nrmlx_en/f?p=NORMLEXPUB%3A13201%3A0%3A%3ANO%3A%3AP13201_COUNTRY_ID%3A102893";
    private const string WipoLexTerms = "https://www.wipo.int/en/web/wipolex/terms-of-use";
    private const string CongressPortal = "https://www.congress.gov/";
    private const string CongressApiHelp = "https://www.loc.gov/apis/additional-apis/congress-dot-gov-api/";
    private const string GovInfoBillStatusArchive = GovInfoBillStatusId.Origin + "/bulkdata/xml/BILLSTATUS";
    private const string ThesisHelp = "https://tez.yok.gov.tr/UlusalTezMerkezi/dosyalar/detayliTarama.pdf";
    private const string ElectronicSalesHelp = "https://www.uyap.gov.tr/e-satis";
    private const string PressAgencySales = "https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP";
    private const string YskFormHelp = CivicPublicationRecords.YskPortal + "/doc/dosyalar/docs/Faaliyet_Raporlari/2021_Yili_Faaliyet_Raporu.pdf";
    private readonly Dictionary<string, OfficialSource> catalog = sources.ToDictionary(item => item.Id, StringComparer.Ordinal);

    internal OfficialSource? Find(JsonElement arguments) =>
        arguments.ValueKind == JsonValueKind.Object &&
        arguments.TryGetProperty("source", out var field) && field.ValueKind == JsonValueKind.String &&
        field.GetString() is { } sourceId ? FindById(sourceId) : null;

    internal OfficialSource? FindById(string sourceId) => catalog.GetValueOrDefault(sourceId == "tcmb-rates" ? "tcmb" : sourceId);

    internal bool IsManualSearch(JsonElement arguments) =>
        IsManualSearch(Find(arguments), arguments.ValueKind == JsonValueKind.Object &&
            arguments.TryGetProperty("query", out var query) && query.ValueKind == JsonValueKind.String
            ? query.GetString() : null);

    internal bool IsManualSearch(SearchRequest request) => IsManualSearch(FindById(request.Source), request.Query);

    private static bool IsManualSearch(OfficialSource? source, string? query) => source switch
    {
        { Id: ThesisCatalogue, StandaloneAccess: CatalogOnly } => true,
        { Id: ThesisCatalogue } => !YokThesisSearchClient.IsSupportedQuery(query?.Trim()),
        { Id: CivicPublicationSearchClient.Ysk } => CivicPublicationSearchClient.IsYskBrowserQuery(query?.Trim()),
        { StandaloneAccess: CatalogOnly, Id: "press-notices" or ElectronicSales or ProcurementSources.DirectProcurement or ProcurementSources.Bulletin or
            TradeRegistryGazetteTools.Source or Kap or Mkk or BorsaIstanbul or Normlex or WipoLex or CongressBills or
            ReferencePublicationSources.EuTransposition } => true,
        _ => false
    };

    internal OfficialBrowserGuidance? ForFailure(string source, string code, string? query = null) =>
        catalog.TryGetValue(source, out var item) ? ForFailure(item, code, query) : null;

    internal static OfficialBrowserGuidance? ForFailure(OfficialSource? source, string code, string? query = null) =>
        source is not null && code is ManualCode or "rate-limited" or "unavailable" or "timeout" or "blocked" or
            "redirect" or "source-changed" or "not-found" or "identity-unverified" or "article-index-unverified" ?
            new(source.Id, BrowserUrl(source, code, query), BrowserLink, Instructions(source.Id), OfficialLocalEvidence.For(source.Id)) : null;

    private static string BrowserUrl(OfficialSource source, string code, string? query) => (source.Id, code) switch
    {
        (IndustryPublicationSearchClient.TurkPatent, ManualCode) => IndustryPublicationSeries.PatentRegistry,
        (CongressBills, ManualCode) => CongressPortal,
        (ReferencePublicationSources.EuTransposition, ManualCode) =>
            ReferencePublicationSources.TranspositionBrowserAddress(query) ?? source.Url,
        _ => source.Url
    };

    private static OfficialBrowserInstructions? Instructions(string sourceId) => sourceId switch
    {
        ElectronicSales => new(ElectronicSalesHelp,
            [ResearchMessages.Get(ResearchMessages.ElectronicSalesBrowserFind), ResearchMessages.Get(ResearchMessages.ElectronicSalesBrowserRead)],
            [new(PressAgencySales, ResearchMessages.Get(ResearchMessages.PressAgencySalesBrowserLink))]),
        ThesisCatalogue => new(ThesisHelp,
            [ResearchMessages.Get(ResearchMessages.ThesisBrowserFind), ResearchMessages.Get(ResearchMessages.ThesisBrowserRead)]),
        CivicPublicationSearchClient.Ysk => new(YskFormHelp,
            [ResearchMessages.Get(ResearchMessages.YskBrowserFind), ResearchMessages.Get(ResearchMessages.YskBrowserRead)]),
        Normlex => new(NormlexHelp, [ResearchMessages.Get(ResearchMessages.NormlexBrowserRead)],
            [new(IloTurkeyMinistryRecords.Address.AbsoluteUri, ResearchMessages.Get(ResearchMessages.NormlexMinistryLink)),
             new(IloCeacrPdfPreview.PublicationUrl, ResearchMessages.Get(ResearchMessages.NormlexCeacrLink)),
             new(NormlexRatifications, ResearchMessages.Get(ResearchMessages.NormlexRatificationsLink)),
             new(NormlexCountryComments, ResearchMessages.Get(ResearchMessages.NormlexCountryCommentsLink))]),
        WipoLex => new(WipoLexTerms, [ResearchMessages.Get(ResearchMessages.WipoLexBrowserRead)]),
        CongressBills => new(CongressApiHelp, [ResearchMessages.Get(ResearchMessages.CongressBrowserRead)],
            [new(GovInfoBillStatusArchive, ResearchMessages.Get(ResearchMessages.CongressGovInfoLink))]),
        ProcurementSources.DirectProcurement => new(ProcurementSources.DirectProcurementHelp,
            [ResearchMessages.Get(ResearchMessages.DirectProcurementBrowserFind), ResearchMessages.Get(ResearchMessages.DirectProcurementBrowserRead)],
            [new(ProcurementSources.DirectProcurementPilot, ResearchMessages.Get(ResearchMessages.DirectProcurementPilotLink))]),
        ProcurementSources.Bulletin => new(ProcurementSources.AutomationNotice,
            [ResearchMessages.Get(ResearchMessages.ProcurementBulletinBrowserRead)]),
        _ => null
    };
}

internal sealed record OfficialBrowserGuidance(string Source, string SourceUrl, string Action,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OfficialBrowserInstructions? Instructions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OfficialLocalEvidence? LocalEvidence = null);

internal sealed record OfficialBrowserInstructions(string HelpUrl, IReadOnlyList<string> Steps,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<OfficialBrowserLink>? RelatedLinks = null);

internal sealed record OfficialBrowserLink(string Url, string Label);
