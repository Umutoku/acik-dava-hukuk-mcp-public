namespace AcikDava.HukukMcp;

internal sealed class OfficialDecisionClient(OfficialTransport transport, TimeProvider clock)
{
    internal Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token) =>
        DecisionReadRequest.SourceOf(source.Id) switch
        {
            CourtDecisionSources.CourtOfCassation => new YargitayDecisionReader(transport, clock).Read(source, authorize, token),
            CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual => new AymDecisionReader(transport, clock).Read(source, authorize, token),
            BedestenSource.Id or CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent =>
                new BedestenDecisionReader(transport, clock).Read(source, authorize, token),
            _ => throw CourtDecisionEvidence.Changed()
        };
}
