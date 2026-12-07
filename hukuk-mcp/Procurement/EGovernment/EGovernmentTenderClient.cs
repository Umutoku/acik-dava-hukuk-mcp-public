namespace AcikDava.HukukMcp;

internal sealed class EGovernmentTenderClient(OfficialTransport transport, TimeProvider clock)
{
    private const int MaximumBytes = 1024 * 1024;

    internal static string? Registration(string query)
    {
        if (!query.StartsWith(ProcurementSources.EGovernmentQueryPrefix, StringComparison.OrdinalIgnoreCase))
            return null;
        var registration = query[ProcurementSources.EGovernmentQueryPrefix.Length..].Trim();
        return ProcurementSearchClient.RegistrationNumber().IsMatch(registration) ? registration : null;
    }

    internal async Task<SearchPage> Search(string source, string registration, Action authorize, CancellationToken cancellation)
    {
        var address = ProcurementSources.EGovernmentTenderPortal + "?asama=detay&kayitNo=" + registration;
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(ProcurementSources.Html);
        var data = await transport.Fetch(request, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
            EGovernmentTenderReader.RequiresVerification);
        var records = EGovernmentTenderReader.Read(data, source, registration, address, clock.GetUtcNow(), cancellation);
        return new SearchPage(records, records.Count, records.Count, SearchScope: source, HasMore: false);
    }
}
