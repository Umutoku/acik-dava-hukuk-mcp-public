namespace AcikDava.HukukMcp;

internal sealed class LegacyTenderDetailClient(OfficialTransport transport, TimeProvider clock)
{
    private const int MaximumBytes = 2 * 1024 * 1024;

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var locator = LegacyTenderLocator.Parse(request.Query) ??
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.LegacyTenderQuery));
        using var message = new HttpRequestMessage(HttpMethod.Get, locator.Address);
        message.Headers.Accept.ParseAdd(ProcurementSources.Html);
        var bytes = await transport.Fetch(message, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var document = await LegacyTenderDetailReader.Read(bytes, locator, clock.GetUtcNow(), cancellation);
        return new([document], 1, 1, SearchScope: ProcurementSources.TenderDetail, HasMore: false);
    }
}
