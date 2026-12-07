using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record ResearchMcpOptions(
    IReadOnlyList<SearchRequest> SearchApprovals,
    IReadOnlyList<string> ReadApprovals,
    IReadOnlyList<InstitutionRequest> InstitutionApprovals,
    string? StateDirectory,
    string? PublicManifest,
    string? PublicCacheDirectory,
    string? ReferenceApproval,
    string? TradeRegistryApproval)
{
    internal static ResearchMcpOptions Parse(string[] args)
    {
        var approvals = new List<SearchRequest>();
        var readApprovals = new List<string>();
        var institutionApprovals = new List<InstitutionRequest>();
        string? stateDirectory = null;
        string? publicManifest = null;
        string? publicCacheDirectory = null;
        string? referenceApproval = null;
        string? tradeRegistryApproval = null;

        for (var index = 0; index < args.Length; index += 2)
        {
            if (index + 1 >= args.Length)
            {
                throw new ArgumentException();
            }

            var value = args[index + 1];
            switch (args[index])
            {
                case "--state-directory":
                    stateDirectory = ReadPath(stateDirectory, value, directory: true);
                    break;
                case LocalSearchRequest.PublicManifestFlag:
                    publicManifest = ReadPath(publicManifest, value);
                    break;
                case PublicCacheStore.DirectoryOption:
                    publicCacheDirectory = ReadPath(publicCacheDirectory, value, directory: true);
                    break;
                case PublicCacheTools.ApprovalOption:
                    referenceApproval = ReadPath(referenceApproval, value);
                    break;
                case TradeRegistryGazetteTools.ApprovalOption:
                    tradeRegistryApproval = ReadPath(tradeRegistryApproval, value);
                    break;
                case "--approve-search" when approvals.Count < 16 && value.Length <= 2048:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        approvals.Add(SearchRequest.Parse(approval.RootElement));
                    }
                    break;
                case "--approve-read" when readApprovals.Count < 16 && DecisionReadRequest.ValidId(value):
                    readApprovals.Add(value);
                    break;
                case "--approve-official" when institutionApprovals.Count < 16 && value.Length <= 512:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        institutionApprovals.Add(InstitutionRequest.Approval(approval.RootElement));
                    }
                    break;
                default:
                    throw new ArgumentException();
            }
        }

        if ((approvals.Count > 0 || readApprovals.Count > 0 || institutionApprovals.Count > 0) && stateDirectory is null)
        {
            throw new ArgumentException();
        }
        if (referenceApproval is not null && publicCacheDirectory is null)
            throw new ArgumentException();

        return new(approvals, readApprovals, institutionApprovals, stateDirectory,
            publicManifest, publicCacheDirectory, referenceApproval, tradeRegistryApproval);
    }

    private static string ReadPath(string? previous, string value, bool directory = false)
    {
        if (previous is not null || !LocalEvidenceFile.IsLocalPath(value))
            throw new ArgumentException();
        var path = Path.GetFullPath(value);
        return directory ? Path.TrimEndingDirectorySeparator(path) : path;
    }
}
