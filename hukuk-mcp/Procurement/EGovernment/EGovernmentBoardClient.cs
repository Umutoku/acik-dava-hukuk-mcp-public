namespace AcikDava.HukukMcp;

internal sealed class EGovernmentBoardClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string SubmitQuery = "?submit";
    internal const string SessionCookie = "TURKIYESESSIONID";
    private const int MaximumBytes = 512 * 1024;

    internal static string? Decision(string query)
    {
        if (!query.StartsWith(ProcurementSources.EGovernmentQueryPrefix, StringComparison.OrdinalIgnoreCase))
            return null;
        var decision = query[ProcurementSources.EGovernmentQueryPrefix.Length..].Trim().ToUpperInvariant();
        return ProcurementSearchClient.DecisionNumber().IsMatch(decision) ? decision : null;
    }

    internal async Task<SearchPage> Search(string decision, Action authorize, CancellationToken cancellation)
    {
        var home = new Uri(ProcurementSources.EGovernmentBoardPortal);
        var submit = new Uri(ProcurementSources.EGovernmentBoardPortal + SubmitQuery);
        var session = new OfficialFormSession(home, submit, result: null, cookieName: SessionCookie);
        using var start = CreateRequest(HttpMethod.Get, home);
        var form = await Send(start);

        using var request = CreateRequest(HttpMethod.Post, submit);
        request.Headers.Referrer = home;
        request.Content = EGovernmentBoardReader.FormContent(form, submit, decision);
        var html = await RequestBudget.RunAfterSpacing(() => Send(request), clock, cancellation);
        return EGovernmentBoardReader.Read(html, decision, clock.GetUtcNow(), cancellation);

        Task<byte[]> Send(HttpRequestMessage message) =>
            transport.Fetch(message, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
                RightsDecisionDocument.RequiresVerification, formSession: session);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, Uri address)
    {
        var request = new HttpRequestMessage(method, address);
        request.Headers.Accept.ParseAdd(ProcurementSources.Html);
        return request;
    }
}
