using System.Net.Http.Json;

namespace AcikDava.HukukMcp;

internal sealed class BedestenSearchClient(OfficialTransport transport, TimeProvider clock)
{
    private const string DecisionEndpoint = BedestenSource.Origin + "/emsal-karar/searchDocuments";

    internal static SearchSource Registration { get; } = new(
        BedestenSource.Supports,
        static (services, request, authorize, cancellation) =>
            new BedestenSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation));

    private async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        var types = BedestenSource.SelectCourtTypes(request.Source);
        using var message = new HttpRequestMessage(HttpMethod.Post, DecisionEndpoint);
        message.Content = JsonContent.Create(new
        {
            applicationName = BedestenSource.ApplicationName,
            paging = true,
            data = new
            {
                pageSize = BedestenSource.PageSize,
                pageNumber = request.Page,
                itemTypeList = types,
                phrase = request.Query,
                sortFields = new[] { "KARAR_TARIHI" },
                sortDirection = "desc"
            }
        });

        var bytes = await transport.Fetch(message, 3 * 1024 * 1024, "application/json", token, authorize);
        return BedestenSearchPayload.Read(bytes, types, clock);
    }
}
