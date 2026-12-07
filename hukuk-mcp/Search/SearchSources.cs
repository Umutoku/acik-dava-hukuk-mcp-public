namespace AcikDava.HukukMcp;

internal static class SearchSources
{
    private static readonly SearchSource[] Registrations =
    [
        ..DomesticAndReferenceSources(),
        ..InternationalAndAcademicSources(),
        CourtPublicationSearchClient.Registration,
        StatuteHistoryClient.Registration,
        DirectDecisionSearchClient.Registration,
        CourtPortalSearchClient.Registration,
        BedestenSearchClient.Registration,
        MevzuatSearchClient.Registration,
        ReferencePublicationSources.TranspositionRegistration,
    ];

    private static SearchSource[] DomesticAndReferenceSources() =>
    [
        LegislativeSearchClient.Registration,
        ProcurementSearchClient.SearchRegistration,
        InstitutionBulletinClient.Registration,
        SayistayAuditSearchClient.Registration,
        UyapStatuteClient.Registration,
        ConsumerCouncilClient.Registration,
        MasakGuideSearchClient.Registration,
        PaymentLegislationClient.Registration,
        AgencyDecisionSearchClient.Registration,
        GibTaxSearchClient.Registration,
        RegulatorDecisionSearchClient.Registration,
        RightsDecisionSearchClient.Registration,
        BoardDecisionSearchClient.Registration,
        IndustryPublicationSearchClient.Registration,
        LaborStandardsSearchClient.Registration,
        MarketPublicationSearchClient.Registration,
        CivicPublicationSearchClient.Registration,
        TradeRemedySearchClient.Registration,
        TitckPublicationSearchClient.Registration,
        PublicInstitutionPublicationSearch.Registration,
        ReferencePublicationSearchClient.Registration,
    ];

    private static SearchSource[] InternationalAndAcademicSources() =>
    [
        EuropeanPublicationSearchClient.Registration,
        EuDecisionSearchClient.Registration,
        HudocExecutionSearchClient.Registration,
        CompetitionOpenDataset.Registration,
        EcliNlSearchClient.Registration,
        EcliDeSearchClient.Registration,
        EcliAtSearchClient.Registration,
        SwedishCaseSearchClient.Registration,
        EcliBeSearchClient.Registration,
        EcliItGazetteSearchClient.Registration,
        EcliFiSearchClient.Registration,
        UniversityThesisSearchClient.Registration,
        YokThesisSearchClient.Registration,
        FinlexPrivacyDecisionSearchClient.Registration,
        FinlexTreatySearchClient.Registration,
        MfaTreatySearchClient.Registration,
        OhchrJurisSearchClient.Registration,
        UkLegislationSearchClient.Registration,
        GovInfoPublicationSearchClient.Registration,
        TreatyStatusSearchClient.Registration,
        InternationalDisputeSearchClient.Registration,
        GovInfoBillStatusSearchClient.Registration,
        CloutSearchClient.Registration,
    ];

    internal static SearchSource? Find(string source) =>
        Array.Find(Registrations, entry => entry.Supports(source));

    internal static void Validate(SearchSource selected, string source, string query, int page, SearchFilters filters)
    {
        // Shared filter checks retain precedence over the matching provider's other constraints.
        foreach (var registration in Registrations)
            if (registration.ValidateSharedFilters || ReferenceEquals(registration, selected))
                registration.Validate?.Invoke(source, query, page, filters);
    }
}
