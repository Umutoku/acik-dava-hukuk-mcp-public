namespace AcikDava.HukukMcp;

internal sealed record OfficialLocalEvidence(string Command, string Instruction)
{
    private const string ElectronicSales = "uyap-esatis";

    internal static OfficialLocalEvidence? For(string source)
    {
        var option = source switch
        {
            ElectronicSales => (UyapSaleNoticePreview.Command, ResearchMessages.ElectronicSalesLocalEvidence),
            ProcurementSources.DirectProcurement => (DirectProcurementPdfPreview.Command, ResearchMessages.ProcurementLocalEvidence),
            ProcurementSources.Bulletin => (LocalSearchRequest.Tool, ResearchMessages.ProcurementBulletinLocalEvidence),
            ReferencePublicationSources.EuTransposition => (LocalSearchRequest.Tool, ResearchMessages.EuTranspositionLocalEvidence),
            RightsDecisionSearchClient.Tihek => (TihekDecisionPreview.Command, ResearchMessages.TihekLocalEvidence),
            OfficialSourceGuidance.Normlex => (IloCeacrPdfPreview.Command, ResearchMessages.IloCeacrPdfArguments),
            IndustryPublicationSearchClient.TurkPatent => (TurkPatentBulletinPreview.Command, ResearchMessages.TurkPatentLocalEvidence),
            EcliItGazetteSearchClient.Source => (ItalyEcliPreview.Command, ResearchMessages.ItalyLocalEvidence),
            _ => ((string?)null, (string?)null)
        };

        return option is (string command, string resource) ? new(command, ResearchMessages.Get(resource)) : null;
    }
}
