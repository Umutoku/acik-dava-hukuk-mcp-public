if (args is ["--package-client", var manifest, var workingDirectory, var version, var executable, .. var launchArguments])
{
    await PackageClientChecks.Run(manifest, workingDirectory, version, executable, launchArguments);
    return;
}

if (args is ["--budget-probe", var state, var address, var now, var code, var retry, var calls, var status, var header])
{
    await BudgetChecks.Probe(state, address, now, code, retry, calls, status, header);
    return;
}

if (args is ["--cache-fixture-server", var cacheDirectory, var budgetDirectory, .. var fixtureOptions])
{
    await PublicCacheFixture.Run(cacheDirectory, budgetDirectory, fixtureOptions.SingleOrDefault());
    return;
}

if (args is ["--batch-fixture-server", var batchBudget])
{
    await ParallelSearchFixture.Run(batchBudget);
    return;
}

if (args is ["--interactive-approval-fixture", var approvalBudget])
{
    await InteractiveApprovalFixture.Run(approvalBudget);
    return;
}

if (args is ["--journal-probe", var journalDirectory, var scenario])
{
    await NetworkJournalChecks.Probe(journalDirectory, scenario);
    return;
}

if (args is ["--gazette-original-probe", var gazetteBudget, var gazetteSample])
{
    await GazettePublicationProbe.Run(gazetteBudget, gazetteSample);
    return;
}

if (args is ["--procurement-live-probe", var budgetDirectoryForProbe, var procurementProbe])
{
    await ProcurementLiveProbe.Run(budgetDirectoryForProbe, procurementProbe);
    return;
}

if (args is ["--masak-live", var stateDirectoryForMasak, var guideQuery])
{
    await MasakGuideChecks.Live(stateDirectoryForMasak, guideQuery);
    return;
}

if (args is ["--reference-fixture", var fixturePath, var sourceId, var identifier])
{
    ReferencePublicationChecks.CheckDownloadedFixture(fixturePath, sourceId, identifier);
    return;
}

var directory = Path.Combine(Path.GetTempPath(), "hukuk-mcp-budget-" + Guid.NewGuid().ToString("N"));
var clock = new ManualClock();
SearchSourceRegistrationChecks.Run();
ArchitectureBoundaryChecks.Run();
InstitutionBulletinChecks.Run();
ReferencePublicationChecks.Run();
await BudgetChecks.Run(Path.Combine(directory, "budget"));
await LegacyTenderDetailChecks.Run();
await EGovernmentTenderChecks.Run(Path.Combine(directory, "e-government-tender"));
await EGovernmentBoardChecks.Run(Path.Combine(directory, "e-government-board"));
await MebDirectProcurementChecks.Run();
DirectProcurementPdfPreviewChecks.Run(Path.Combine(directory, "local-direct-procurement-pdf"));
DenizliTenderNoticeChecks.Run(Path.Combine(directory, "local-denizli-tender-notice"));
IneboluSaleArchiveChecks.Run();
KocaeliSaleArchiveChecks.Run();
UyapSaleNoticePreviewChecks.Run(Path.Combine(directory, "local-uyap-sale-notice"));
TedCpvChecks.Run();
OkasDictionaryChecks.Run();
await NetworkJournalChecks.Run(Path.Combine(directory, "journal"));
await SearchChecks.Run(Path.Combine(directory, "search"), clock);
await DecisionAvailabilityChecks.Run(Path.Combine(directory, "decision-availability"));
await DecisionReadChecks.Run(Path.Combine(directory, "read"), clock);
StatuteArticleChecks.Run();
StatuteTopicChecks.Run();
await LegislationSearchChecks.Run(Path.Combine(directory, "legislation"), clock);
await InstitutionChecks.Run(Path.Combine(directory, "institutions"), clock);
await CourtPortalChecks.Run(Path.Combine(directory, "courts"), clock);
await ProcurementChecks.Run(Path.Combine(directory, "procurement"), clock);
SayistayAuditChecks.Run();
ConsumerCouncilChecks.Run();
await MasakGuideChecks.Run();
PaymentLegislationChecks.Run();
AgencyDecisionChecks.Run();
GibTaxChecks.Run();
RegulatorDecisionChecks.Run();
await RightsDecisionChecks.Run();
await PublicInstitutionPublicationChecks.Run();
BoardDecisionChecks.Run();
IndustryPublicationChecks.Run();
await TradeRegistryGazetteChecks.Run();
LaborPublicationChecks.Run();
MarketPublicationChecks.Run();
CivicPublicationChecks.Run();
TradeRemedyChecks.Run();
TitckPublicationChecks.Run();
EuropeanPublicationChecks.Run();
EuDecisionChecks.Run();
HudocExecutionChecks.Run();
await CompetitionOpenDatasetChecks.Run();
EcliNlChecks.Run();
EcliDeChecks.Run();
EcliAtChecks.Run();
SwedishCaseChecks.Run();
EcliBeChecks.Run();
EcliItGazetteChecks.Run();
EcliFiChecks.Run();
await YokThesisChecks.Run(directory);
AnkaraUniversityThesisChecks.Run();
HacettepeThesisChecks.Run();
FinlexPrivacyDecisionChecks.Run();
FinlexTreatyChecks.Run();
MfaTreatyChecks.Run();
UkLegislationChecks.Run();
OhchrJurisChecks.Run();
await StatuteHistoryCoverageChecks.Run();
await StatuteHistoryCorpusChecks.Run();
LegiArticleChecks.Run();
JudilibreDecisionChecks.Run(Path.Combine(directory, "judilibre-local"));
DilaCassDecisionChecks.Run(Path.Combine(directory, "dila-cass-local"));
IloCeacrPdfChecks.Run(Path.Combine(directory, "ilo-ceacr-local"));
ItalyEcliChecks.Run(Path.Combine(directory, "italy-ecli-local"));
GovInfoPublicationChecks.Run();
GovInfoRecordChecks.Run();
GovInfoConstitutionChecks.Run();
TreatyStatusChecks.Run();
InternationalDisputeChecks.Run();
GovInfoBillStatusChecks.Run();
CloutChecks.Run();
CourtPublicationChecks.Run();
PetitionUdfChecks.Run();
UyapStatuteChecks.Run();
SearchSourceCardsChecks.Run(clock);
CitationChecks.Run();
StatuteCitationHandoffChecks.Run();
await LocalIndexChecks.Run(Path.Combine(directory, "local-index"));
QuoteExpiryChecks.Run(Path.Combine(directory, "quote-expiry"));
