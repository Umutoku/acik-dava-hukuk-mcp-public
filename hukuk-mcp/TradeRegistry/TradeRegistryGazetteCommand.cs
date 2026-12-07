using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class TradeRegistryGazetteCommand
{
    internal const string PreviewCommand = "trade-registry-preview";
    private const string ApprovalFlag = "--prepare-approval";
    private const int MaximumInputCharacters = 2_048;

    internal static async Task<int> Run(string[] args, TextReader input, TextWriter output, TextWriter error,
        TimeProvider? clock = null, CancellationToken cancellation = default)
    {
        try
        {
            var share = args is [PreviewCommand, _, ApprovalFlag];
            if ((!share && args is not [PreviewCommand, _]) || !TradeRegistryGazettePdf.ValidPath(args[1]))
                throw TradeRegistryGazetteRequest.Invalid();
            var buffer = new char[MaximumInputCharacters + 1];
            var length = await input.ReadBlockAsync(buffer, cancellation);
            if (length > MaximumInputCharacters)
                throw TradeRegistryGazetteRequest.Invalid();
            var selection = TradeRegistryGazetteRequest.Parse(buffer.AsMemory(0, length));
            var path = Path.GetFullPath(args[1]);
            var evidence = TradeRegistryGazettePdf.Verify(path, selection, cancellation);
            var approval = share
                ? new TradeRegistryGazetteApproval(path, evidence.Sha256, selection,
                    (clock ?? TimeProvider.System).GetUtcNow() + TradeRegistryGazetteApproval.Duration)
                : null;
            await output.WriteLineAsync(JsonSerializer.Serialize(new { evidence, approval }, LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure failure)
        {
            await error.WriteLineAsync(JsonSerializer.Serialize(new { failure.Code, failure.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }
}
