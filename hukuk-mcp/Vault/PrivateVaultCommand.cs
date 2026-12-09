using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class PrivateVaultCommand
{
    internal const string ApproveMcpOutput = "--approve-private-mcp-output";
    private const string Create = "private-vault-create";
    private const string Replace = "private-vault-replace";
    private const string Mcp = "private-vault-mcp";
    private const string ScopeOption = "--private-vault-scope";

    internal static bool Handles(string command) => command is Create or Replace or Mcp;

    internal static async Task<int> Run(string[] args)
    {
        try
        {
            if (args.Length < 2)
                throw PrivateVault.Fail("invalid-parameters", ResearchMessages.VaultArguments);
            var vault = OpenLocal(args[1]);
            string? previous = null;
            string selection;
            switch (args)
            {
                case [Create, _, var createSelection] when LocalEvidenceFile.IsLocalPath(createSelection):
                    selection = createSelection;
                    break;
                case [Replace, _, var replacement, var revision]
                    when LocalEvidenceFile.IsLocalPath(replacement) && LocalEvidenceFile.IsLowerSha256(revision):
                    selection = replacement;
                    previous = revision;
                    break;
                case [Mcp, _, ScopeOption, var scope, ApproveMcpOutput] when LocalEvidenceFile.IsLocalPath(scope):
                    await RunServer(new(vault, Path.GetFullPath(scope)));
                    return 0;
                case [Mcp, _, ScopeOption, var ocrScope, ApproveMcpOutput, VaultOcrApproval.Option, var ocrApproval]
                    when LocalEvidenceFile.IsLocalPath(ocrScope) && LocalEvidenceFile.IsLocalPath(ocrApproval):
                    await RunServer(new(vault, Path.GetFullPath(ocrScope), VaultOcrApproval.Read(Path.GetFullPath(ocrApproval))));
                    return 0;
                default:
                    throw PrivateVault.Fail("needs-review", ResearchMessages.VaultArguments);
            }
            var (vaultId, vaultRevision) = vault.Save(Path.GetFullPath(selection), previous, CancellationToken.None);
            Console.WriteLine(JsonSerializer.Serialize(new { vaultId, vaultRevision }, LocalSearchRequest.Wire));
            return 0;
        }
        catch (Exception error) when (error is ResearchFailure or ArgumentException or NotSupportedException)
        {
            var failure = error as ResearchFailure ?? PrivateVault.Fail("invalid-parameters", ResearchMessages.VaultArguments);
            Console.Error.WriteLine(JsonSerializer.Serialize(new { failure.Code, failure.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static PrivateVault OpenLocal(string path)
    {
        if (!LocalEvidenceFile.IsLocalPath(path) ||
            !Path.GetExtension(path).Equals(PrivateVault.Extension, StringComparison.OrdinalIgnoreCase))
            throw PrivateVault.Fail("invalid-parameters", ResearchMessages.VaultArguments);
        var password = Environment.GetEnvironmentVariable(PrivateVault.PasswordVariable);
        Environment.SetEnvironmentVariable(PrivateVault.PasswordVariable, null);
        if (password is not { Length: >= 12 and <= 256 } || string.IsNullOrWhiteSpace(password))
            throw PrivateVault.Fail("needs-review", ResearchMessages.VaultPassword);
        return new(Path.GetFullPath(path), password);
    }

    private static Task RunServer(PrivateVaultTools tools) =>
        McpToolProtocol.RunLocalProfile(AppInfo.PrivateMcpName, PrivateVaultTools.ToolNames,
            (parameters, cancellation) => tools.Run(parameters?.Name,
                JsonSerializer.SerializeToElement(parameters?.Arguments, LocalSearchRequest.Wire), cancellation));
}
