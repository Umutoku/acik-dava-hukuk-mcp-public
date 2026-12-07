using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;

namespace AcikDava.HukukMcp;

internal sealed class PublicCacheTools(PublicCacheStore? store, string? approvalPath, TimeProvider clock)
{
    internal const string ListTool = "public_cache_list";
    internal const string ReferenceTool = "public_local_reference";
    internal const string PreviewCommand = "public-reference-preview";
    internal const string ApprovalOption = "--approve-local-reference";
    internal const string ResourceUri = "ui://acik-dava/public-source-cards.html";
    private const string MediaType = "text/html;profile=mcp-app";
    private const int CardLimit = 20;
    private const int MaxApprovalBytes = 2048;
    private static readonly TimeSpan ApprovalDuration = TimeSpan.FromMinutes(10);
    private readonly object gate = new();
    private readonly HashSet<PublicReferenceApproval> consumed = [];

    internal static bool Handles(string? name) => name is ListTool or ReferenceTool;

    internal CallToolResult Run(string name, JsonElement arguments, CancellationToken cancellation)
    {
        if (arguments.ValueKind != JsonValueKind.Object && arguments.ValueKind != JsonValueKind.Null)
            throw Invalid();
        var fields = arguments.ValueKind == JsonValueKind.Object ? arguments.EnumerateObject().ToArray() : [];
        if (name == ReferenceTool)
        {
            if (fields.Length != 0)
                throw Invalid();
            return McpToolProtocol.Success(JsonSerializer.Serialize(ReadReference(cancellation), LocalSearchRequest.Wire));
        }

        var query = fields switch
        {
            [] => "",
            [{ Name: "query", Value.ValueKind: JsonValueKind.String } field] => NormalizeQuery(field.Value.GetString()),
            _ => throw Invalid()
        };
        var snapshot = store?.List(query, cancellation) ?? new([], 0, 0);
        var records = snapshot.Records.Select(record => new SearchDocument(record.Id, record.Source, record.Title,
            record.Url, record.Court, record.EsasNo, record.KararNo, record.DecisionDate, record.RetrievedAt,
            record.Sha256, State: record.State, Version: record.Version));
        return new CallToolResult
        {
            Content = [new TextContentBlock { Text = JsonSerializer.Serialize(records, LocalSearchRequest.Wire) }],
            StructuredContent = JsonSerializer.SerializeToElement(new
            {
                cards = snapshot.Records.Take(CardLimit).Select(record => new
                {
                    record.Source, record.Title, record.Court, record.EsasNo, record.KararNo, record.DecisionDate,
                    record.RetrievedAt, record.State
                }),
                snapshot.Total,
                skipped = snapshot.Skipped
            }, LocalSearchRequest.Wire)
        };
    }

    internal static int RunPreview(string[] args)
    {
        try
        {
            if (args.Length is < 2 or > 3 || !LocalEvidenceFile.IsLocalPath(args[1]))
                throw Invalid();
            var query = NormalizeQuery(args.Length == 3 ? args[2] : "");
            var cache = new PublicCacheStore(Path.GetFullPath(args[1]));
            var bundle = Bundle(cache.List(query, CancellationToken.None));
            if (bundle.Count == 0)
                throw Review();
            var approval = new PublicReferenceApproval(query, PublicCacheStore.Digest(bundle),
                TimeProvider.System.GetUtcNow() + ApprovalDuration);
            Console.WriteLine(JsonSerializer.Serialize(new { bundle, approval }, LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure error)
        {
            Console.Error.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    private PublicReferenceBundle ReadReference(CancellationToken cancellation)
    {
        lock (gate)
        {
            cancellation.ThrowIfCancellationRequested();
            var approval = ReadApproval();
            var now = clock.GetUtcNow();
            consumed.RemoveWhere(grant => grant.ExpiresAt <= now);
            if (approval is null || store is null || consumed.Contains(approval))
                throw Review();

            var bundle = Bundle(store.List(approval.Query, cancellation));
            if (bundle.Count == 0 || PublicCacheStore.Digest(bundle) != approval.Digest || ReadApproval() != approval)
                throw Review();
            cancellation.ThrowIfCancellationRequested();
            consumed.Add(approval);
            return bundle;
        }
    }

    private PublicReferenceApproval? ReadApproval()
    {
        if (approvalPath is null)
            return null;
        try
        {
            LocalEvidenceFile.RequireRegularDirectory(Path.GetDirectoryName(approvalPath)!);
            if (PublicCacheStore.ReadBounded(approvalPath, MaxApprovalBytes) is not { } bytes)
                return null;
            var approval = JsonSerializer.Deserialize<PublicReferenceApproval>(LocalEvidenceFile.JsonBytes(bytes), LocalSearchRequest.Wire);
            var now = clock.GetUtcNow();
            return approval is { } && approval.Query == NormalizeQuery(approval.Query) && LocalEvidenceFile.IsLowerSha256(approval.Digest) &&
                approval.ExpiresAt > now && approval.ExpiresAt <= now + ApprovalDuration ? approval : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ResearchFailure)
        {
            return null;
        }
    }

    private static PublicReferenceBundle Bundle(PublicCacheSnapshot snapshot)
    {
        var cards = snapshot.Records.Take(CardLimit).Select(record =>
        {
            var fields = new Dictionary<string, string>
            {
                ["retrievedAt"] = record.RetrievedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture)
            };
            foreach (var (name, value) in new[] { ("court", record.Court), ("esasNo", record.EsasNo),
                ("kararNo", record.KararNo), ("decisionDate", record.DecisionDate), ("sha256", record.Sha256) })
                if (value.Length > 0)
                    fields.Add(name, value);
            return new PublicReferenceCard(record.Id, record.Source, record.Title, record.Url, record.Kind, record.State, fields);
        }).ToArray();
        return new(cards, cards.Length);
    }

    internal static Resource DescribeResource() => new()
    {
        Uri = ResourceUri,
        Name = ResearchMessages.Get(ResearchMessages.PublicCacheCardsName),
        MimeType = MediaType
    };

    internal static ReadResourceResult ReadResource(string? uri)
    {
        if (uri != ResourceUri)
            throw new McpProtocolException(ResearchMessages.Get(ResearchMessages.PublicCacheResourceMissing), McpErrorCode.ResourceNotFound);
        using var stream = typeof(PublicCacheTools).Assembly.GetManifestResourceStream("PublicCacheCards")!;
        using var reader = new StreamReader(stream);
        return new ReadResourceResult
        {
            Contents = [new TextResourceContents
            {
                Uri = ResourceUri, MimeType = MediaType, Text = reader.ReadToEnd(),
                Meta = new JsonObject { ["ui"] = new JsonObject
                {
                    ["csp"] = new JsonObject { ["connectDomains"] = new JsonArray(), ["resourceDomains"] = new JsonArray() }
                } }
            }]
        };
    }

    private static string NormalizeQuery(string? text) =>
        text is { Length: <= 160 } && !text.Any(char.IsControl) ? text.Trim() : throw Invalid();

    private static ResearchFailure Invalid() => new("invalid-parameters", ResearchMessages.Get(ResearchMessages.PublicCacheQuery));
    private static ResearchFailure Review() => new("needs-review", ResearchMessages.Get(ResearchMessages.PublicCacheApproval));

    private sealed record PublicReferenceApproval(string Query, string Digest, DateTimeOffset ExpiresAt);
    private sealed record PublicReferenceCard(string Key, string Origin, string Title, string Url, string Kind,
        string Coverage, Dictionary<string, string> Fields);
    private sealed record PublicReferenceBundle(PublicReferenceCard[] Cards, int Count, bool NetworkUsed = false);
}
