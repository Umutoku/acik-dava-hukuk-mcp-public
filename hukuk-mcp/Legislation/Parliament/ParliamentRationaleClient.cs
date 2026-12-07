namespace AcikDava.HukukMcp;

internal sealed class ParliamentRationaleClient(OfficialTransport transport, TimeProvider clock)
{
    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token)
    {
        var id = Guid.Parse(input.Query).ToString("D");
        using var get = new HttpRequestMessage(HttpMethod.Get, LegislativeSources.Parliament + ParliamentRationaleEvidence.BillPath + id);
        var html = await transport.Fetch(get, 1024 * 1024, "text/html", token, authorize);
        var record = ParliamentRationaleEvidence.ReadProposal(html, id, input.Source, clock);
        using var getPdf = new HttpRequestMessage(HttpMethod.Get, record.Url);
        var bytes = await transport.FetchFollowing(get.RequestUri!, getPdf, 24 * 1024 * 1024, "application/pdf", token);
        return ParliamentRationaleEvidence.ReadText(bytes, record, input, token);
    }
}
