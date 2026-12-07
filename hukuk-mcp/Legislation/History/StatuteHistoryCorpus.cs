using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class StatuteHistoryCorpus
{
    internal const string Command = "history-corpus-save";
    internal const string ManifestName = "public-index.json";
    internal const string DocumentName = "mevzuat.txt";
    internal const string SourceLabel = "Tarihsel mevzuat";
    private const string HistoricalState = "historical-version";
    private const string EvidenceName = "evidence.json";
    private static readonly string[] EvidenceFields =
    [
        "asOf", "acceptedOn", "publicationDate", "effectiveFrom", "effectiveThrough", "reviewedThrough",
        "evidenceObservedOn", "gazetteIssue", "enactment", "paragraph", "changeArticle", "transition",
        "sourceDocumentYears", "textProvenance", "reuseBasis", "reuseBasisUrl", "passageSha256",
        "originalTextEvidenceUrl", "amendmentTextEvidenceUrl", "textEvidenceUrl"
    ];

    internal static (string Directory, SearchRequest Request, string StateDirectory) Parse(string[] args)
    {
        if (args is not [Command, "--state-directory", var stateDirectory, "--approve-output", var destination,
            "--query", var query, "--effective-on", var effectiveOn] ||
            !LocalEvidenceFile.IsLocalPath(stateDirectory) || !LocalEvidenceFile.IsLocalPath(destination) ||
            !LocalSearchRequest.SafeText(query, 160))
            throw new ResearchFailure("invalid-target", ResearchMessages.Get(ResearchMessages.HistoryCorpusArguments));

        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        RequireNewDestination(target);
        var request = new SearchRequest(LegislativeSources.History, query, 1, new SearchFilters(EffectiveOn: effectiveOn));
        StatuteHistoryClient.Validate(request.Source, request.Query, request.Page, request.Filters);
        return (target, request, Path.GetFullPath(stateDirectory));
    }

    internal static object Save(string target, SearchDocument record, CancellationToken cancellation)
    {
        RequireNewDestination(target);
        if (record.Source != LegislativeSources.History || record.State != HistoricalState ||
            !LocalEvidenceFile.IsLowerSha256(record.Sha256) ||
            record.Details is not { } sourceEvidence || !sourceEvidence.TryGetValue("asOf", out var asOf) ||
            !SearchRequest.TryDate(asOf, out _) || string.IsNullOrWhiteSpace(record.Text) ||
            !sourceEvidence.TryGetValue("passageSha256", out var trustedHash) || Hash(Encoding.UTF8.GetBytes(record.Text)) != trustedHash)
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.UnverifiedEvidence));

        var selected = EvidenceFields.Where(sourceEvidence.ContainsKey)
            .ToDictionary(field => field, field => sourceEvidence[field], StringComparer.Ordinal);
        var title = $"{record.Title} · {asOf}";
        var document = Encoding.UTF8.GetBytes($"{title}\n\n{record.Text}\n\n{record.Url}\n" +
            string.Join('\n', selected.Select(field => $"{field.Key}={field.Value}")) + "\n");
        var grant = new LocalIndexGrant("history-" + trustedHash[..24] + "-" + asOf, DocumentName, title,
            SourceLabel, Hash(document), record.Url);
        if (!LocalIndexManifest.Valid(grant, LocalCorpus.Public))
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.UnverifiedEvidence));

        var stage = Path.Combine(Path.GetDirectoryName(target)!, ".history-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            File.WriteAllBytes(Path.Combine(stage, DocumentName), document);
            File.WriteAllBytes(Path.Combine(stage, EvidenceName), JsonSerializer.SerializeToUtf8Bytes(new
            {
                source = record.Source, record.Url, record.RetrievedAt, sourceDocumentSha256 = record.Sha256,
                documentSha256 = grant.Sha256, evidence = selected
            }, LocalSearchRequest.Wire));
            var manifest = new LocalIndexManifest(LocalIndexManifest.ScopeName(LocalCorpus.Public), [grant]);
            File.WriteAllBytes(Path.Combine(stage, ManifestName), JsonSerializer.SerializeToUtf8Bytes(manifest, LocalSearchRequest.Wire));
            cancellation.ThrowIfCancellationRequested();
            RequireNewDestination(target);
            Directory.Move(stage, target);
        }
        finally
        {
            if (Directory.Exists(stage))
            {
                File.Delete(Path.Combine(stage, DocumentName));
                File.Delete(Path.Combine(stage, EvidenceName));
                File.Delete(Path.Combine(stage, ManifestName));
                Directory.Delete(stage);
            }
        }
        return new { manifest = Path.Combine(target, ManifestName), id = grant.Id, sha256 = grant.Sha256 };
    }

    private static void RequireNewDestination(string target)
    {
        if (Path.GetDirectoryName(target) is not { } parent || Directory.Exists(target) || File.Exists(target))
            throw new ResearchFailure("invalid-target", ResearchMessages.Get(ResearchMessages.HistoryCorpusArguments));
        LocalEvidenceFile.RequireRegularDirectory(parent);
    }

    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
}
