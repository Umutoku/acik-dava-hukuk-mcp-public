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
    string? TradeRegistryApproval,
    bool InteractivePublicApproval = false)
{
    internal const string BatchApprovalFlag = "--approve-search-batch";
    internal const string SearchApprovalFlag = "--approve-search";
    internal const string OfficialApprovalFlag = "--approve-official";
    internal const string InteractiveApprovalFlag = "--interactive-public-approval";
    private const int MaximumBatchApprovals = 16;
    internal IReadOnlyList<BedestenReferenceApproval> BedestenReferences { get; init; } = [];

    internal static ResearchMcpOptions Parse(string[] args)
    {
        var approvals = new List<SearchRequest>();
        var readApprovals = new List<string>();
        var bedestenReferences = new Dictionary<string, BedestenReferenceApproval>(StringComparer.Ordinal);
        var institutionApprovals = new List<InstitutionRequest>();
        string? stateDirectory = null;
        string? publicManifest = null;
        string? publicCacheDirectory = null;
        string? referenceApproval = null;
        string? tradeRegistryApproval = null;
        var approvedBatches = new List<SearchBatchInput>();
        var interactivePublicApproval = false;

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
                case InteractiveApprovalFlag when !interactivePublicApproval && value == "true":
                    interactivePublicApproval = true;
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
                case SearchApprovalFlag when approvals.Count < 16 && value.Length <= 2048:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        approvals.Add(SearchRequest.Parse(approval.RootElement));
                    }
                    break;
                case BatchApprovalFlag when approvedBatches.Count < MaximumBatchApprovals && value.Length <= 24 * 1024:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        approvedBatches.Add(SearchBatchInput.Parse(approval.RootElement, refine: false));
                    }
                    break;
                case DecisionReadRequest.ApprovalFlag when readApprovals.Count < 16 && DecisionReadRequest.ValidId(value):
                    readApprovals.Add(value);
                    break;
                case BedestenReferenceApproval.Flag when bedestenReferences.Count < 16 && value.Length <= 512:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        var reference = BedestenReferenceApproval.Parse(approval.RootElement);
                        if (!bedestenReferences.TryAdd(reference.Id, reference))
                            throw new ArgumentException();
                    }
                    break;
                case OfficialApprovalFlag when institutionApprovals.Count < 16 && value.Length <= 512:
                    using (var approval = JsonDocument.Parse(value))
                    {
                        institutionApprovals.Add(InstitutionRequest.Approval(approval.RootElement));
                    }
                    break;
                default:
                    throw new ArgumentException();
            }
        }

        approvals.AddRange(approvedBatches.SelectMany(batch => batch.ApprovedPages()));

        if ((interactivePublicApproval || approvals.Count > 0 || readApprovals.Count > 0 || institutionApprovals.Count > 0 ||
            bedestenReferences.Count > 0) &&
            stateDirectory is null)
        {
            throw new ArgumentException();
        }
        if (referenceApproval is not null && publicCacheDirectory is null)
            throw new ArgumentException();

        return new(approvals, readApprovals, institutionApprovals, stateDirectory,
            publicManifest, publicCacheDirectory, referenceApproval, tradeRegistryApproval, interactivePublicApproval)
        {
            BedestenReferences = bedestenReferences.Values.ToArray()
        };
    }

    private static string ReadPath(string? previous, string value, bool directory = false)
    {
        if (previous is not null || !LocalEvidenceFile.IsLocalPath(value))
            throw new ArgumentException();
        var path = Path.GetFullPath(value);
        return directory ? Path.TrimEndingDirectorySeparator(path) : path;
    }
}
