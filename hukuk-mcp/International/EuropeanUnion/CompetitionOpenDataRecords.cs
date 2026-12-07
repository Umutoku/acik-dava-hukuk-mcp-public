using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class CompetitionOpenDataRecords
{
    private const string Publisher = "European Commission, Directorate-General for Competition";
    private const string CaseOrigin = "https://" + OfficialBudgetHosts.EuCompetition + "/cases/";
    private const string DocumentHost = "ec.europa.eu";
    private const int PageSize = 20;

    internal static bool IsCaseNumber(string number) =>
        number.Length == 8 && number.StartsWith("AT.", StringComparison.Ordinal) &&
        number.AsSpan(3).IndexOfAnyExceptInRange('0', '9') < 0;

    internal static JsonDocument Open(byte[] bytes)
    {
        try
        {
            return JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 32 });
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    internal static int ValidateSnapshot(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) throw Changed();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in root.EnumerateObject())
        {
            if (!IsCaseNumber(item.Name) || !seen.Add(item.Name) || seen.Count > 10000 ||
                item.Value.ValueKind != JsonValueKind.Object || !item.Value.TryGetProperty("metadata", out var metadata) ||
                metadata.ValueKind != JsonValueKind.Object || Field(metadata, "caseNumber") != item.Name ||
                Field(metadata, "caseInstrument") != "Antitrust & Cartels")
                throw Changed();
        }
        return seen.Count > 0 ? seen.Count : throw Changed();
    }

    internal static SearchPage Parse(JsonElement root, SearchRequest request, DateTimeOffset observedAt)
    {
        var number = request.Query.ToUpperInvariant();
        if (!root.TryGetProperty(number, out var item))
            return new([], 0, PageSize, SearchScope: CompetitionOpenDataset.Source);

        var metadata = item.GetProperty("metadata");
        var title = Field(metadata, "caseTitle");
        var category = Field(metadata, "caseCartel");
        if (title.Length == 0 || category is not ("Antitrust" or "Cartel")) throw Changed();
        if (!item.TryGetProperty("decisions", out var decisions) || decisions.ValueKind != JsonValueKind.Array)
            throw Changed();

        var documents = new List<SearchDocument>();
        foreach (var decision in decisions.EnumerateArray())
        {
            if (decision.ValueKind != JsonValueKind.Object || !decision.TryGetProperty("metadata", out var row))
                throw Changed();
            var reference = Field(row, "decisionNumber");
            var date = Field(row, "decisionAdoptionDate");
            if (!Guid.TryParseExact(reference, "B", out _) || !DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var adoptionDate) ||
                !EuDecisionSearchClient.InRange(adoptionDate, request.Filters))
                continue;

            var officialCase = CaseOrigin + number;
            var publicDocument = FindPublicDocument(decision, number.AsSpan(3));
            var details = new Dictionary<string, string>
            {
                ["documentKind"] = "commission-open-data-decision",
                ["proof"] = "commission-open-data-metadata",
                ["caseCategory"] = category,
                ["caseNumber"] = number,
                ["publisherDecisionId"] = reference,
                ["decisionType"] = Label(row, "decisionTypes"),
                ["datasetUrl"] = CompetitionOpenDataset.DatasetAddress,
                ["caseUrl"] = officialCase
            };
            if (publicDocument is not null)
                details["documentUrl"] = publicDocument.AbsoluteUri;
            documents.Add(new SearchDocument($"{CompetitionOpenDataset.Source}:{number}:{reference}", CompetitionOpenDataset.Source, title,
                publicDocument?.AbsoluteUri ?? officialCase,
                Publisher, number, "", date, observedAt) { Details = details });
        }
        var matches = documents.DistinctBy(d => d.Id).OrderByDescending(d => d.DecisionDate, StringComparer.Ordinal)
            .ThenBy(d => d.Id, StringComparer.Ordinal).ToArray();
        return new(matches.Skip((request.Page - 1) * PageSize).Take(PageSize).ToArray(), matches.Length, PageSize,
            SearchScope: CompetitionOpenDataset.Source);
    }

    private static Uri? FindPublicDocument(JsonElement decision, ReadOnlySpan<char> caseNumber)
    {
        if (!decision.TryGetProperty("decisionAttachments", out var attachments) ||
            attachments.ValueKind != JsonValueKind.Array)
            return null;

        Uri? first = null;
        foreach (var attachment in attachments.EnumerateArray())
        {
            if (attachment.ValueKind != JsonValueKind.Object || !attachment.TryGetProperty("metadata", out var row) ||
                !Uri.TryCreate(Field(row, "attachmentLink"), UriKind.Absolute, out var address) ||
                address.Scheme != Uri.UriSchemeHttps || address.IdnHost != DocumentHost || !address.IsDefaultPort ||
                address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
                continue;

            var match = PublishedPdf().Match(address.AbsolutePath);
            if (!match.Success || !match.Groups["case"].ValueSpan.SequenceEqual(caseNumber) ||
                (match.Groups["directory"].Success && !match.Groups["directory"].ValueSpan.SequenceEqual(caseNumber)))
                continue;
            if (Field(row, "attachmentLanguage").Equals("EN", StringComparison.OrdinalIgnoreCase)) return address;
            first ??= address;
        }
        return first;
    }

    private static string Field(JsonElement row, string name)
    {
        if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0 ||
            value[0].ValueKind != JsonValueKind.String)
            return "";
        var first = value[0].GetString()!;
        return first.Length <= 512 ? first : "";
    }

    private static string Label(JsonElement row, string name)
    {
        var encoded = Field(row, name);
        if (!encoded.StartsWith('{')) return encoded;
        using var parsed = JsonDocument.Parse(encoded);
        return parsed.RootElement.TryGetProperty("label", out var label) && label.ValueKind == JsonValueKind.String
            ? label.GetString()! : "";
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.CompetitionDatasetInvalid));

    [GeneratedRegex(@"^/competition/antitrust/(?:cases1/[0-9]+/AT_|cases/dec_docs/(?<directory>[0-9]{5})/)(?<case>[0-9]{5})_[0-9_]+\.pdf$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex PublishedPdf();
}
