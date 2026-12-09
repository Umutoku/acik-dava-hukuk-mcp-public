using System.Globalization;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AcikDava.HukukMcp;

internal sealed class InteractiveSearchApproval(PublicSearch search, OfficialSourceGuidance guidance)
{
    internal const string DeclinedCode = "approval-declined";
    private const string ConsentField = "allowPublicRequests";
    private static readonly TimeSpan PromptTimeout = TimeSpan.FromMinutes(2);
    private readonly SemaphoreSlim promptGate = new(1);

    internal async Task<bool> Declined(McpServer? server, IEnumerable<SearchRequest> requests, CancellationToken cancellation)
    {
        if (server?.ClientCapabilities?.Elicitation is not { } capability ||
            capability.Form is null && capability.Url is not null)
            return false;

        await promptGate.WaitAsync(cancellation);
        try
        {
            var pending = requests.Distinct()
                .Where(request => !guidance.IsManualSearch(request) && !search.HasApproval(request))
                .ToArray();
            if (pending.Length == 0)
                return false;

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            deadline.CancelAfter(PromptTimeout);
            ElicitResult response;
            try
            {
                response = await server.ElicitAsync(new ElicitRequestParams
                {
                    Message = Describe(pending),
                    RequestedSchema = new ElicitRequestParams.RequestSchema
                    {
                        Properties = new Dictionary<string, ElicitRequestParams.PrimitiveSchemaDefinition>
                        {
                            [ConsentField] = new ElicitRequestParams.BooleanSchema
                            {
                                Description = ResearchMessages.Get(ResearchMessages.InteractiveSearchApprovalConsent),
                                Default = false
                            }
                        },
                        Required = [ConsentField]
                    }
                }, deadline.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception error) when (error is InvalidOperationException or McpException)
            {
                // Clients without a working form keep the existing local approval path.
                return false;
            }

            cancellation.ThrowIfCancellationRequested();
            if (!response.IsAccepted || response.Content?.TryGetValue(ConsentField, out var consent) != true ||
                consent.ValueKind != JsonValueKind.True)
                return true;

            search.Grant(pending);
            return false;
        }
        finally
        {
            promptGate.Release();
        }
    }

    private string Describe(SearchRequest[] requests)
    {
        var message = new StringBuilder(ResearchMessages.Get(ResearchMessages.InteractiveSearchApprovalPrompt));
        foreach (var group in requests.GroupBy(request => request with { Page = 1 }))
        {
            var request = group.Key;
            var source = guidance.FindById(request.Source)?.Name ?? request.Source;
            var pages = string.Join(", ", group.Select(item => item.Page.ToString(CultureInfo.InvariantCulture)));
            var filters = SearchBatchInput.ToWire(request).GetProperty("filters");
            message.AppendLine().AppendFormat(CultureInfo.CurrentUICulture,
                ResearchMessages.Get(ResearchMessages.InteractiveSearchApprovalScope), source, request.Query, pages);
            if (filters.EnumerateObject().Any())
                message.Append(' ').AppendFormat(CultureInfo.CurrentUICulture,
                    ResearchMessages.Get(ResearchMessages.InteractiveSearchApprovalFilters), filters.GetRawText());
        }
        return message.ToString();
    }
}
