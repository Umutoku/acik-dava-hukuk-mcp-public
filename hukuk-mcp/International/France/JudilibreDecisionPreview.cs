using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class JudilibreDecisionPreview
{
    internal const string Command = "judilibre-decision-preview";
    private const string ApproveJson = "--approve-json";
    private const string Id = "--id";
    private const string Court = "Cour de cassation";
    private const string PublisherDecisions = "https://www.courdecassation.fr/decision/";
    private const string PublisherDataset = "https://www.data.gouv.fr/datasets/api-judilibre";
    private const string Evidence = "approved-local-judilibre-json";
    private const int MaximumJsonBytes = 8 * 1024 * 1024;
    private const int MaximumBatchResults = 100;
    private const int MaximumDockets = 100;

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            output.WriteLine(JsonSerializer.Serialize(Preview(args), LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure error)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static JudilibreDecisionResult Preview(string[] args)
    {
        if (args is not [Command, ApproveJson, var path, Id, var id] ||
            !LocalEvidenceFile.IsLocalPath(path) || !Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase) ||
            OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') || !DecisionId().IsMatch(id))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.JudilibrePreviewArguments));

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), MaximumJsonBytes, CancellationToken.None);
            using var document = JsonDocument.Parse(bytes.AsMemory(bytes.Length - LocalEvidenceFile.JsonBytes(bytes).Length),
                new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            RequireUniqueProperties(root);
            var isBatch = root.TryGetProperty("results", out var results);
            var decision = isBatch ? SelectBatchDecision(root, results, id) : root;
            if (RequiredString(decision, "id") != id)
                throw Identity();
            if (RequiredString(decision, "jurisdiction") is not ("cc" or Court) ||
                !SearchRequest.TryDate(RequiredString(decision, "decision_date"), out var date))
                throw Invalid();

            var primary = RequiredString(decision, "number");
            if (!DocketNumber().IsMatch(primary))
                throw Invalid();
            var numbers = ReadDockets(decision, primary);
            var ecli = ReadEcli(decision, date);
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            return new(Evidence, isBatch ? "export-batch" : "decision", id, Court, date, primary, numbers, ecli,
                PublisherDecisions + id, PublisherDataset, hash);
        }
        catch (JsonException)
        {
            throw Invalid();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    private static JsonElement SelectBatchDecision(JsonElement root, JsonElement results, string id)
    {
        if (root.TryGetProperty("id", out _) || !TryReadCount(root, "batch_size", out var size) || size < 1 ||
            !TryReadCount(root, "total", out var total) || results.ValueKind != JsonValueKind.Array ||
            results.GetArrayLength() > Math.Min(MaximumBatchResults, size) || results.GetArrayLength() > total)
            throw Invalid();

        JsonElement selected = default;
        foreach (var candidate in results.EnumerateArray())
        {
            RequireUniqueProperties(candidate);
            var candidateId = RequiredString(candidate, "id");
            if (!DecisionId().IsMatch(candidateId))
                throw Invalid();
            if (candidateId != id)
                continue;
            if (selected.ValueKind != JsonValueKind.Undefined)
                throw Identity();
            selected = candidate;
        }
        return selected.ValueKind == JsonValueKind.Undefined ? throw Identity() : selected;
    }

    private static string[] ReadDockets(JsonElement decision, string primary)
    {
        if (!decision.TryGetProperty("numbers", out var numbers) || numbers.ValueKind == JsonValueKind.Null)
            return [primary];
        if (numbers.ValueKind != JsonValueKind.Array || numbers.GetArrayLength() > MaximumDockets)
            throw Invalid();
        var dockets = new HashSet<string>(StringComparer.Ordinal) { primary };
        foreach (var value in numbers.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } docket || !DocketNumber().IsMatch(docket))
                throw Invalid();
            dockets.Add(docket);
        }
        return dockets.Order(StringComparer.Ordinal).ToArray();
    }

    private static string? ReadEcli(JsonElement decision, DateOnly date)
    {
        if (!decision.TryGetProperty("ecli", out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } ecli)
            throw Invalid();
        if (ecli.Length == 0)
            return null;
        var match = EcliPattern().Match(ecli);
        if (!match.Success || match.Groups["year"].Value != date.Year.ToString("D4", CultureInfo.InvariantCulture))
            throw Invalid();
        return ecli;
    }

    private static void RequireUniqueProperties(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw Invalid();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (element.EnumerateObject().Any(property => !names.Add(property.Name)))
            throw Invalid();
    }

    private static string RequiredString(JsonElement element, string key) =>
        element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } result
            ? result : throw Invalid();

    private static bool TryReadCount(JsonElement element, string key, out int value)
    {
        value = 0;
        return element.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.Number &&
            property.TryGetInt32(out value) && value >= 0;
    }

    private static ResearchFailure Invalid() =>
        new("invalid-judilibre-json", ResearchMessages.Get(ResearchMessages.JudilibrePreviewInvalid));

    private static ResearchFailure Identity() =>
        new("judilibre-identity-unverified", ResearchMessages.Get(ResearchMessages.JudilibrePreviewIdentity));

    [GeneratedRegex(@"\A[0-9a-f]{24}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionId();

    [GeneratedRegex(@"\A[0-9]{2}-[0-9]{2}\.[0-9]{3}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocketNumber();

    [GeneratedRegex(@"\AECLI:FR:CCASS:(?<year>[0-9]{4}):[A-Z0-9.]{1,25}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EcliPattern();
}

internal sealed record JudilibreDecisionResult(string Proof, string RecordShape, string Id, string Court, DateOnly DecisionDate,
    string Docket, string[] Dockets, string? Ecli, string SourceUrl, string SourceDataset, string Sha256);
