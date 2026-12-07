using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed record SearchBatchInput(SearchRequest[] Searches, string? Focus, string Mode)
{
    internal const int MaximumSources = 5;
    internal const string BatchTool = "public_search_batch";
    internal const string RefineTool = "public_search_refine";
    internal const string NarrowMode = "narrow";
    internal const string ReplaceMode = "replace";
    internal const string NeedsReview = "needs-review";
    private const string SearchesField = "searches";
    private const string FocusField = "focus";
    private const string ModeField = "mode";
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal static SearchBatchInput Parse(JsonElement argument, bool refine, OfficialSourceGuidance? guidance = null)
    {
        if (argument.ValueKind != JsonValueKind.Object)
            throw Invalid();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in argument.EnumerateObject())
        {
            if (!seen.Add(field.Name) || field.Name != SearchesField && (!refine || field.Name is not (FocusField or ModeField)))
                throw Invalid();
        }
        if (!argument.TryGetProperty(SearchesField, out var searches) || searches.ValueKind != JsonValueKind.Array ||
            searches.GetArrayLength() is < 1 or > MaximumSources)
            throw Invalid();
        var requests = searches.EnumerateArray()
            .Select(request => SearchRequest.Parse(request, guidance?.IsManualSearch(request) == true))
            .ToArray();
        if (requests.DistinctBy(item => item.Source).Count() != requests.Length)
            throw Invalid();
        var focus = ReadString(FocusField);
        var mode = ReadString(ModeField) ?? NarrowMode;
        if (focus is not null && !SearchRequest.IsPublicQuery(focus) || mode is not (NarrowMode or ReplaceMode) ||
            mode == ReplaceMode && focus is null)
            throw Invalid();
        return new(requests, focus?.Trim(), mode);

        string? ReadString(string key)
        {
            if (!argument.TryGetProperty(key, out var value))
                return null;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : throw Invalid();
        }
    }

    internal static JsonElement ToWire(SearchRequest request) => JsonSerializer.SerializeToElement(request, Wire);

    private static ResearchFailure Invalid() =>
        new("invalid-parameters", ResearchMessages.Get(ResearchMessages.SearchBatchInvalid));
}
