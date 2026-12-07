using System.Net.Http.Json;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class BedestenDecisionReader(OfficialTransport transport, TimeProvider clock)
{
    private const string Endpoint = BedestenSource.Origin + "/emsal-karar/getDocumentContent";

    internal async Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        message.Content = JsonContent.Create(new
        {
            applicationName = BedestenSource.ApplicationName,
            data = new { documentId = source.Id[(source.Id.IndexOf(':') + 1)..] }
        });

        var response = await transport.Fetch(message, 5 * 1024 * 1024, "application/json", token, authorize);
        try
        {
            using var json = JsonDocument.Parse(response);
            var data = json.RootElement.GetProperty("data");
            var bytes = data.GetProperty("content").GetBytesFromBase64();
            var version = data.TryGetProperty("version", out var field) && field.TryGetInt32(out var number) ? number : 0;
            var document = CourtDecisionEvidence.Build(source, bytes, data.GetProperty("mimeType").GetString(), clock, token, version);
            if (DecisionReadRequest.IsBedestenId(source.Id))
                return document;
            BedestenDecisionEvidence.Verify(document);
            return document with
            {
                Url = BedestenSource.DecisionPortal + source.Id[(source.Id.IndexOf(':') + 1)..],
                Details = new Dictionary<string, string> { ["portalResultUrl"] = source.Url }
            };
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw CourtDecisionEvidence.Changed();
        }
    }
}
