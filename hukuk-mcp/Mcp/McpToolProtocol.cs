using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AcikDava.HukukMcp;

internal static class McpToolProtocol
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static async Task RunLocalProfile(string name, IEnumerable<string> toolNames,
        Func<CallToolRequestParams?, CancellationToken, ValueTask<CallToolResult>> callTool)
    {
        var tools = toolNames.Select(ReadTool).ToArray();
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        await using var server = McpServer.Create(new StreamServerTransport(input, output, name), new()
        {
            ServerInfo = new() { Name = name, Version = AppInfo.Version },
            Capabilities = new() { Tools = new() { ListChanged = false } },
            Handlers = new()
            {
                ListToolsHandler = (_, _) => ValueTask.FromResult(new ListToolsResult { Tools = tools }),
                CallToolHandler = (context, cancellation) => callTool(context.Params, cancellation)
            }
        });
        await server.RunAsync();
    }

    internal static Tool ReadTool(string name)
    {
        using var stream = OpenResource("ToolContracts");
        using var document = JsonDocument.Parse(stream);
        var definition = document.RootElement.EnumerateArray().Single(
            item => item.GetProperty("name").GetString() == name);
        return definition.Deserialize<Tool>(Json)
            ?? throw new InvalidDataException("Katalog araç sözleşmesi okunamadı.");
    }

    private static Stream OpenResource(string name) =>
        typeof(McpToolProtocol).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidDataException("Paket içi katalog kaynağı bulunamadı.");

    internal static CallToolResult Success(string data) => new()
    {
        Content = [new TextContentBlock { Text = data }]
    };

    internal static CallToolResult StructuredSuccess<T>(T data)
    {
        var structured = JsonSerializer.SerializeToElement(data, Json);
        return new CallToolResult
        {
            StructuredContent = structured,
            Content = [new TextContentBlock { Text = structured.GetRawText() }]
        };
    }

    internal static CallToolResult Error(string code, string message, DateTimeOffset? retryAt = null,
        OfficialBrowserGuidance? guidance = null, OfficialSupportDraft? issueDraft = null, string? failureKind = null) => new()
    {
        IsError = true,
        Content = [new TextContentBlock
        {
            Text = JsonSerializer.Serialize(new ToolError(code, message, retryAt, guidance, issueDraft, failureKind), Json)
        }]
    };

    private sealed record ToolError(string Code, string Message, DateTimeOffset? RetryAt,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OfficialBrowserGuidance? Guidance,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OfficialSupportDraft? IssueDraft,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FailureKind);
}
