namespace AcikDava.HukukMcp;

internal static class OfficialNetwork
{
    internal static HttpClient CreateClient()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip,
            UseCookies = false,
            UseProxy = false,
            MaxResponseHeadersLength = 32,
            ConnectTimeout = TimeSpan.FromSeconds(8)
        });
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AcikDava-HukukMcp/0.1");
        return client;
    }

    internal static OfficialTransport CreateTransport(HttpClient http, TimeProvider clock, string directory) =>
        new(http, new RequestBudget(directory, clock), clock, new PublicNetworkJournal(directory));
}
