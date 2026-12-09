using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed record SearchBatchInput(SearchRequest[] Searches, string? Focus, string Mode, int MaxPages = 1,
    string[]? Topics = null, bool AutoRefine = false)
{
    internal const int MaximumSources = 12;
    internal const int MaximumTopics = 12;
    internal const string BatchTool = "public_search_batch";
    internal const string RefineTool = "public_search_refine";
    internal const string NarrowMode = "narrow";
    internal const string ReplaceMode = "replace";
    internal const string ExpandMode = "expand";
    internal const string NeedsReview = "needs-review";
    private const string SearchesField = "searches";
    private const string FocusField = "focus";
    private const string ModeField = "mode";
    private const string MaxPagesField = "maxPages";
    private const string TopicsField = "topics";
    private const string AutoRefineField = "autoRefine";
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
            var allowed = field.Name is SearchesField or MaxPagesField ||
                (refine ? field.Name is FocusField or ModeField or TopicsField : field.Name == AutoRefineField);
            if (!seen.Add(field.Name) || !allowed)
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
        if (focus is not null && !SearchRequest.IsPublicQuery(focus) || mode is not (NarrowMode or ReplaceMode or ExpandMode) ||
            mode == ReplaceMode && focus is null)
            throw Invalid();
        string[]? topics = null;
        if (argument.TryGetProperty(TopicsField, out var rawTopics))
        {
            if (mode != ExpandMode || rawTopics.ValueKind != JsonValueKind.Array || rawTopics.GetArrayLength() is < 1 or > MaximumTopics)
                throw Invalid();
            topics = rawTopics.EnumerateArray().Select(ReadPublicTerm).ToArray();
        }
        var maxPages = 1;
        if (argument.TryGetProperty(MaxPagesField, out var pages) &&
            (pages.ValueKind != JsonValueKind.Number || !pages.TryGetInt32(out maxPages) ||
                maxPages is < 1 or > SearchRequest.MaximumPage))
            throw Invalid();
        var autoRefine = argument.TryGetProperty(AutoRefineField, out var automatic)
            ? automatic.ValueKind is JsonValueKind.True or JsonValueKind.False ? automatic.GetBoolean() : throw Invalid()
            : false;
        return new(requests, focus?.Trim(), mode, maxPages, topics, autoRefine);

        string? ReadString(string key)
        {
            if (!argument.TryGetProperty(key, out var value))
                return null;
            return value.ValueKind == JsonValueKind.String ? value.GetString() : throw Invalid();
        }
    }

    internal static JsonElement ToWire(SearchRequest request) => JsonSerializer.SerializeToElement(request, Wire);

    internal static object ToBatchWire(IEnumerable<SearchRequest> requests, int maxPages)
    {
        var searches = requests.Select(ToWire).ToArray();
        return maxPages == 1 ? (object)new { searches } : new { searches, maxPages };
    }

    private static string ReadPublicTerm(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && SearchRequest.IsPublicQuery(value.GetString())
            ? value.GetString()!.Trim()
            : throw Invalid();

    internal static JsonElement? NextPageArguments(SearchRequest request)
    {
        if (request.Page >= SearchRequest.MaximumPage)
            return null;

        var arguments = ToWire(request with { Page = request.Page + 1 });
        try
        {
            SearchRequest.Parse(arguments);
            return arguments;
        }
        catch (ResearchFailure)
        {
            return null;
        }
    }

    internal IEnumerable<SearchRequest> ApprovedPages()
    {
        foreach (var initial in Searches)
        {
            var request = initial;
            for (var page = 1; page <= MaxPages; page++)
            {
                yield return request;
                if (page == MaxPages || NextPageArguments(request) is null)
                    break;
                request = request with { Page = request.Page + 1 };
            }
        }
    }

    private static ResearchFailure Invalid() =>
        new("invalid-parameters", ResearchMessages.Get(ResearchMessages.SearchBatchInvalid));
}
