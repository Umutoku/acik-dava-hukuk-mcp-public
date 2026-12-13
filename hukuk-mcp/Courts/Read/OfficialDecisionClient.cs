namespace AcikDava.HukukMcp;

internal sealed class OfficialDecisionClient(OfficialTransport transport, TimeProvider clock)
{
    internal async Task<SearchDocument> ReadReference(BedestenReferenceApproval reference, Action authorize,
        CancellationToken token)
    {
        var document = await Read(reference.Document(clock.GetUtcNow()), authorize, token);
        BedestenDecisionEvidence.VerifyReference(document);
        return document with { Details = new Dictionary<string, string> { ["identityVerification"] = "official-decision-text" } };
    }

    internal Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token) =>
        DecisionReadRequest.SourceOf(source.Id) switch
        {
            CourtDecisionSources.CourtOfCassation => new YargitayDecisionReader(transport, clock).Read(source, authorize, token),
            CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual => new AymDecisionReader(transport, clock).Read(source, authorize, token),
            PortalJudgmentReader.Dispute or PortalJudgmentReader.Sayistay =>
                new PortalJudgmentReader(transport, clock).Read(source, authorize, token),
            BedestenSource.Id or CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent =>
                new BedestenDecisionReader(transport, clock).Read(source, authorize, token),
            _ => throw CourtDecisionEvidence.Changed()
        };
}
