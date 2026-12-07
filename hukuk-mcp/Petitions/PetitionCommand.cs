using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace AcikDava.HukukMcp;

internal static class PetitionCommand
{
    private const string Preview = "petition-export-preview";
    private const string Save = "petition-export-save";
    private const string PrivateMcp = "private-petition-mcp";
    private const string ApproveOutput = "--approve-output";
    private const string ApproveMcpOutput = PrivateVaultCommand.ApproveMcpOutput;
    private const string Target = "--target";
    private const string PublicEvidence = "--public-sources";
    private const int MaximumInput = 4096;

    internal static bool Handles(string command) => command is PetitionPair.Tool or Preview or Save or PrivateMcp;

    internal static async Task<int> Run(string[] args)
    {
        try
        {
            if (args.Length < 2 || !LocalEvidenceFile.IsLocalPath(args[1]))
                throw LocalEvidenceFile.Unavailable();
            var comparison = new PetitionComparison(Path.GetFullPath(args[1]));
            if (args[0] == PrivateMcp)
            {
                if (args is not [PrivateMcp, _, ApproveMcpOutput])
                    throw PetitionComparison.Error("needs-review", ResearchMessages.PetitionMcpApproval);
                await RunPrivateServer(comparison);
                return 0;
            }
            var validArguments = args switch
            {
                [PetitionPair.Tool, _] => true,
                [Preview, _, Target, _] or [Save, _, ApproveOutput, _] => true,
                [Preview, _, Target, _, PublicEvidence, _] or [Save, _, ApproveOutput, _, PublicEvidence, _] =>
                    LocalEvidenceFile.IsLocalPath(args[5]),
                _ => false
            };
            if (!validArguments)
                throw PetitionComparison.Error("needs-review", ResearchMessages.PetitionTarget);

            Console.InputEncoding = System.Text.Encoding.UTF8;
            var input = new char[MaximumInput + 1];
            var length = await Console.In.ReadBlockAsync(input, 0, input.Length);
            if (length > MaximumInput)
                throw Invalid();
            using var json = JsonDocument.Parse(input.AsMemory(0, length));
            object result;
            if (args[0] == PetitionPair.Tool)
                result = comparison.Compare(Parse<PetitionPair>(json.RootElement), CancellationToken.None).Comparison;
            else
            {
                var target = PetitionExport.Destination(args[3]);
                var request = Parse<PetitionExportRequest>(json.RootElement);
                if (args[0] == Preview && request.PreviewSha256 is not null ||
                    args[0] == Save && request.PreviewSha256 is null)
                    throw PetitionComparison.Error("needs-review", ResearchMessages.PetitionPreviewMismatch);
                var export = new PetitionExport(comparison, args.Length == 6 ? Path.GetFullPath(args[5]) : null);
                result = args[0] == Save
                    ? export.Save(request, target, CancellationToken.None)
                    : export.Preview(request, target, CancellationToken.None).Preview;
            }
            await Console.Out.WriteLineAsync(JsonSerializer.Serialize(result, LocalSearchRequest.Wire));
            return 0;
        }
        catch (Exception failure) when (failure is ResearchFailure or JsonException)
        {
            var error = failure as ResearchFailure ?? Invalid();
            await Console.Error.WriteLineAsync(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    private static Task RunPrivateServer(PetitionComparison comparison) =>
        McpToolProtocol.RunLocalProfile(AppInfo.PrivateMcpName, [PetitionPair.Tool],
            (parameters, cancellation) => RunComparison(parameters, comparison, cancellation));

    private static ValueTask<CallToolResult> RunComparison(CallToolRequestParams? parameters,
        PetitionComparison comparison, CancellationToken cancellation)
    {
        try
        {
            if (parameters?.Name != PetitionPair.Tool)
                throw PetitionComparison.Error("invalid-tool", ResearchMessages.PetitionMcpApproval);
            var args = JsonSerializer.SerializeToElement(parameters.Arguments, LocalSearchRequest.Wire);
            var review = comparison.Compare(Parse<PetitionPair>(args), cancellation);
            return ValueTask.FromResult(McpToolProtocol.Success(
                JsonSerializer.Serialize(review.Comparison, LocalSearchRequest.Wire)));
        }
        catch (Exception failure) when (failure is ResearchFailure or JsonException)
        {
            var error = failure as ResearchFailure ?? Invalid();
            return ValueTask.FromResult(McpToolProtocol.Error(error.Code, error.Message));
        }
    }

    private static T Parse<T>(JsonElement input) where T : class =>
        input.ValueKind == JsonValueKind.Object && input.EnumerateObject().All(property => property.Value.ValueKind != JsonValueKind.Null)
            ? input.Deserialize<T>(LocalSearchRequest.Wire) ?? throw Invalid()
            : throw Invalid();

    private static ResearchFailure Invalid() => PetitionComparison.Error("invalid-parameters", ResearchMessages.PetitionInput);
}
