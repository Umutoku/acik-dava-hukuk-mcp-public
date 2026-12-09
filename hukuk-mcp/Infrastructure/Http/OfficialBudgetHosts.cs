namespace AcikDava.HukukMcp;

internal static class OfficialBudgetHosts
{
    internal const string Bedesten = "bedesten.adalet.gov.tr";
    internal const string Yargitay = "karararama-services.yargitay.gov.tr";
    internal const string Mevzuat = "www.mevzuat.gov.tr";
    internal const string ConsumerCouncil = "tuketici.ticaret.gov.tr";
    internal const string MasakPublicDocuments = "ms.hmb.gov.tr";
    internal const string RevenueAdministration = "gib.gov.tr";
    internal const string CommunicationsAuthority = "www.btk.gov.tr";
    internal const string BankingAuthority = "www.bddk.org.tr";
    internal const string EnergyAuthority = "www.epdk.gov.tr";
    internal const string Kdk = "kararlar.ombudsman.gov.tr";
    internal const string Tihek = "www.tihek.gov.tr";
    internal const string Tbb = "www.barobirlik.org.tr";
    internal const string Hsk = "www.hsk.gov.tr";
    internal const string Ethics = "www.etik.gov.tr";
    internal const string Rtuk = "www.rtuk.gov.tr";
    internal const string Seddk = "www.seddk.gov.tr";
    internal const string SeddkAlias = "seddk.gov.tr";
    internal const string TurkPatent = "www.turkpatent.gov.tr";
    internal const string TurkPatentFiles = "webim.turkpatent.gov.tr";
    internal const string TurkPatentRegistry = "ci.turkpatent.gov.tr";
    internal const string TspbPublic = "tspb.org.tr";
    internal const string SpkLegislation = "mevzuat.spk.gov.tr";
    internal const string Sgk = "www.sgk.gov.tr";
    internal const string SgkAlias = "sgk.gov.tr";
    internal const string SgkHitap = "hitap.sgk.gov.tr";
    internal const string IskurPortal = "www.iskur.gov.tr";
    internal const string Kgk = "kgk.gov.tr";
    internal const string KgkAlias = "www.kgk.gov.tr";
    internal const string Titck = "www.titck.gov.tr";
    internal const string Ysk = "www.ysk.gov.tr";
    internal const string Sbb = "www.sbb.gov.tr";
    internal const string Inhak = "inhak.adalet.gov.tr";
    internal const string Aym = "kararlarbilgibankasi.anayasa.gov.tr";
    internal const string AymPolitical = "siyasipartikararlar.anayasa.gov.tr";
    internal const string Hudoc = "hudoc.echr.coe.int";
    internal const string HudocExecution = "hudoc.exec.coe.int";
    internal const string Publications = "publications.europa.eu";
    internal const string TedApi = "api.ted.europa.eu";
    internal const string EuCompetition = "competition-cases.ec.europa.eu";
    internal const string EuCompetitionPolicy = "competition-policy.ec.europa.eu";
    internal const string Edpb = "www.edpb.europa.eu";
    internal const string EuCompetitionOpenData = "compcases-open-data-portal-files-prod.s3.eu-west-1.amazonaws.com";
    internal const string UkLegislation = "www.legislation.gov.uk";
    internal const string RechtspraakData = "data.rechtspraak.nl";
    internal const string GermanFederalLaw = "testphase.rechtsinformationen.bund.de";
    internal const string AustrianRisData = "data.bka.gv.at";
    internal const string SwedishCourtPublications = "rattspraxis.etjanst.domstol.se";
    internal const string BelgianConstitutionalCourt = "fr.const-court.be";
    internal const string ItalianGazette = "www.gazzettaufficiale.it";
    internal const string ItalianCourtOpenData = "dati.cortecostituzionale.it";
    internal const string FinlexPublic = "www.finlex.fi";
    internal const string AnkaraUniversityRepository = "dspace.ankara.edu.tr";
    internal const string HacettepeRepository = "openaccess.hacettepe.edu.tr";
    internal const string YokThesis = "tez.yok.gov.tr";
    internal const string FinlexOpenData = "opendata.finlex.fi";
    internal const string ForeignMinistryTreatyDatabase = "ua.mfa.gov.tr";
    internal const string OhchrJuris = "juris.ohchr.org";
    internal const string Hcch = "www.hcch.net";
    internal const string Wto = "www.wto.org";
    internal const string Icsid = "icsid.worldbank.org";
    internal const string Wipo = "www.wipo.int";
    internal const string GovInfo = "www.govinfo.gov";
    internal const string UnTreaties = "treaties.un.org";
    internal const string LabourMinistry = "www.csgb.gov.tr";
    internal const string JudicialAssistance = "diabgm.adalet.gov.tr";
    internal const string CustomsPublications = "koop.ticaret.gov.tr";
    internal const string Uncitral = "uncitral.un.org";
    internal const string DanistayPublications = "www.danistay.gov.tr";
    internal const string AymNotices = "www.anayasa.gov.tr";
    internal const string SgkKaysis = "kms.kaysis.gov.tr";
    private static readonly HashSet<string> Allowed = new(StringComparer.Ordinal)
    {
        Bedesten,
        Mevzuat,
        Yargitay,
        "kyb.uyap.gov.tr",
        Aym,
        AymPolitical,
        "kararlar.uyusmazlik.gov.tr",
        "www.sayistay.gov.tr",
        LegislativeSources.GazetteHost,
        LegislativeSources.GazetteAlias,
        LegislativeSources.ParliamentHost,
        LegislativeSources.ParliamentCdnHost,
        ProcurementSources.ArchiveHost,
        ProcurementSources.PortalHost,
        ProcurementSources.EGovernmentHost,
        ProcurementSources.DiyarbakirMebHost,
        IneboluSaleArchiveClient.Host,
        KocaeliSaleArchiveClient.Host,
        BulletinSources.SpkHost,
        SpkLegislation,
        BulletinSources.CommerceHost,
        BulletinSources.CommerceAlias,
        ConsumerCouncil,
        BulletinSources.InsuranceHost,
        "dergipark.org.tr",
        Publications,
        Hudoc,
        HudocExecution,
        "www.kvkk.gov.tr",
        "www.rekabet.gov.tr",
        "www.tcmb.gov.tr",
        MasakPublicDocuments,
        RevenueAdministration,
        CommunicationsAuthority,
        BankingAuthority,
        EnergyAuthority,
        Kdk,
        Tihek,
        Tbb,
        Hsk,
        Ethics,
        Rtuk,
        Seddk,
        SeddkAlias,
        TurkPatent,
        TurkPatentFiles,
        TurkPatentRegistry,
        TspbPublic,
        Sgk,
        SgkAlias,
        SgkHitap,
        IskurPortal,
        Kgk,
        KgkAlias,
        Titck,
        Ysk,
        Sbb,
        Inhak,
        TedApi,
        EuCompetitionPolicy,
        EuCompetitionOpenData,
        Edpb,
        UkLegislation,
        RechtspraakData,
        GermanFederalLaw,
        AustrianRisData,
        SwedishCourtPublications,
        BelgianConstitutionalCourt,
        ItalianGazette,
        ItalianCourtOpenData,
        FinlexPublic,
        AnkaraUniversityRepository,
        HacettepeRepository,
        YokThesis,
        FinlexOpenData,
        ForeignMinistryTreatyDatabase,
        OhchrJuris,
        Hcch,
        Wto,
        Icsid,
        Wipo,
        GovInfo,
        UnTreaties,
        LabourMinistry,
        JudicialAssistance,
        CustomsPublications,
        Uncitral,
        DanistayPublications,
        AymNotices,
        SgkKaysis,
        ReferencePublicationSources.MediationHost,
        ReferencePublicationSources.ExpertHost,
        ReferencePublicationSources.ConciliationHost,
        ReferencePublicationSources.LandRegistryHost,
        ReferencePublicationSources.ForensicMedicineHost,
        ReferencePublicationSources.CanadaHost,
        ReferencePublicationSources.EcfrHost,
    };

    internal static IEnumerable<string> Hosts => Allowed;

    internal static string Resolve(Uri? address)
    {
        if (address is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 } ||
            !Allowed.Contains(address.IdnHost))
            throw new ResearchFailure("unsupported-source", ResearchMessages.Get(ResearchMessages.BudgetUnknownHost));
        return address.IdnHost;
    }
}
