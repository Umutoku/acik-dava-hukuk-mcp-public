using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace AcikDava.HukukMcp;

internal sealed record TradeRegistryGazetteApproval(string Path, string Sha256,
    TradeRegistryGazetteRequest Selection, DateTimeOffset ExpiresAt)
{
    internal static readonly TimeSpan Duration = TimeSpan.FromMinutes(10);

    internal bool IsActive(DateTimeOffset now) =>
        ExpiresAt > now && ExpiresAt <= now + Duration && LocalEvidenceFile.IsLowerSha256(Sha256) &&
        Selection is { IsValid: true } && TradeRegistryGazettePdf.ValidPath(Path);
}

internal sealed class TradeRegistryGazetteTools(string? approvalPath, TimeProvider clock)
{
    internal const string Source = "trade-registry-gazette";
    internal const string Tool = "public_trade_registry_read";
    internal const string ApprovalOption = "--approve-trade-registry";
    private const int MaximumApprovalBytes = 4_096;
    private readonly object gate = new();
    private readonly HashSet<TradeRegistryGazetteApproval> consumed = [];

    internal CallToolResult Run(JsonElement arguments, CancellationToken cancellation)
    {
        if (arguments.ValueKind != JsonValueKind.Null &&
            (arguments.ValueKind != JsonValueKind.Object || arguments.EnumerateObject().Any()))
            throw TradeRegistryGazetteRequest.Invalid();

        lock (gate)
        {
            var now = clock.GetUtcNow();
            consumed.RemoveWhere(approval => approval.ExpiresAt <= now);
            var active = ReadApproval(cancellation);
            if (active is null || consumed.Contains(active))
                throw Review();

            var evidence = TradeRegistryGazettePdf.Verify(active.Path, active.Selection, cancellation, active.Sha256);
            if (ReadApproval(cancellation) != active)
                throw Review();

            cancellation.ThrowIfCancellationRequested();
            var result = McpToolProtocol.Success(JsonSerializer.Serialize(evidence, LocalSearchRequest.Wire));
            consumed.Add(active);
            return result;
        }
    }

    private TradeRegistryGazetteApproval? ReadApproval(CancellationToken cancellation)
    {
        if (approvalPath is null)
            return null;
        try
        {
            var bytes = LocalEvidenceFile.ReadFile(approvalPath, MaximumApprovalBytes, cancellation, allowReplaceWhileReading: true);
            var approval = JsonSerializer.Deserialize<TradeRegistryGazetteApproval>(LocalEvidenceFile.JsonBytes(bytes), LocalSearchRequest.Wire);
            return approval?.IsActive(clock.GetUtcNow()) == true ? approval : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    internal static ResearchFailure Review() => new("needs-review",
        ResearchMessages.Get(ResearchMessages.TradeRegistryApproval));
}
