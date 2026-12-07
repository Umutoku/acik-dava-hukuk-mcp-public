using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class QuoteCommand
{
    private const string Preview = "private-quotes-preview";
    private const string Approve = "private-quotes-approve";
    private const string Mcp = "private-quotes-mcp";
    private const string ConnectionOption = "--quote-connection";
    private const string RecipientOption = "--quote-recipient";
    private const string ApproveLocal = "--approve-local-quotes";
    private const string ApproveExternal = "--approve-external-model";
    private const string EnableExternal = "--allow-external-model-output";

    internal static bool Handles(string command) => command is Preview or Approve or Mcp;

    internal static async Task<int> Run(string[] args)
    {
        try
        {
            if (args.Length < 2)
                throw QuoteApproval.Invalid();
            var vault = PrivateVaultCommand.OpenLocal(args[1]);
            var cancellation = CancellationToken.None;
            object outcome;
            switch (args)
            {
                case [Preview, _, var selection] when LocalEvidenceFile.IsLocalPath(selection):
                {
                    using var opened = vault.Open(null, cancellation);
                    var preview = QuoteApproval.Prepare(opened, QuoteApproval.ReadSelection(selection, cancellation), cancellation);
                    vault.RequireRevision(preview.VaultRevision, cancellation);
                    outcome = new { preview, previewSha256 = QuoteApproval.PreviewDigest(preview) };
                    break;
                }
                case [Approve, _, var selection, var target, var digest, var consent] when
                    LocalEvidenceFile.IsLocalPath(selection) && LocalEvidenceFile.IsLocalPath(target) &&
                    LocalEvidenceFile.IsLowerSha256(digest):
                {
                    var prepared = QuoteApproval.ReadSelection(selection, cancellation);
                    if (consent != (prepared.Mode == QuoteApproval.External ? ApproveExternal : ApproveLocal))
                        throw QuoteApproval.Review();
                    using var opened = vault.Open(null, cancellation, quoteApprovalKey: true);
                    var preview = QuoteApproval.Prepare(opened, prepared, cancellation);
                    if (QuoteApproval.PreviewDigest(preview) != digest)
                        throw QuoteApproval.Review();
                    var grant = QuoteApproval.Save(opened, preview, Path.GetFullPath(target), TimeProvider.System,
                        () => vault.RequireRevision(preview.VaultRevision, cancellation), cancellation);
                    outcome = new { grant.ConnectionId, grant.Recipient, grant.Mode, grant.ExpiresAt, quoteCount = grant.Quotes.Length };
                    break;
                }
                default:
                {
                    var (path, connection) = LaunchArguments(args);
                    await RunServer(new(vault, path, connection, TimeProvider.System));
                    return 0;
                }
            }
            Console.WriteLine(JsonSerializer.Serialize(outcome, LocalSearchRequest.Wire));
            return 0;
        }
        catch (Exception error) when (error is ResearchFailure or ArgumentException or NotSupportedException)
        {
            var failure = error as ResearchFailure ?? QuoteApproval.Invalid();
            Console.Error.WriteLine(JsonSerializer.Serialize(new { failure.Code, failure.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    private static (string Path, QuoteConnection Connection) LaunchArguments(string[] args)
    {
        if (args is not ([Mcp, _, _, ConnectionOption, _, RecipientOption, _] or
            [Mcp, _, _, ConnectionOption, _, RecipientOption, _, EnableExternal]) ||
            !LocalEvidenceFile.IsLocalPath(args[2]) || !PetitionPair.Id(args[4]) || !QuoteApproval.ValidRecipient(args[6]))
            throw QuoteApproval.Invalid();
        return (Path.GetFullPath(args[2]), new(args[4], args[6], args.Length == 8 ? QuoteApproval.External : QuoteApproval.Local));
    }

    private static Task RunServer(QuoteTools tools) =>
        McpToolProtocol.RunLocalProfile(AppInfo.QuotesMcpName, QuoteTools.ToolNames,
            (parameters, cancellation) => tools.Run(parameters?.Name,
                JsonSerializer.SerializeToElement(parameters?.Arguments, LocalSearchRequest.Wire), cancellation));
}
