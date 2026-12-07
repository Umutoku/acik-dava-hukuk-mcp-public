using System.Globalization;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class DirectDecisionPayload
{
    internal const int PageSize = 10;

    internal static SearchPage Parse(byte[] bytes, SearchRequest input,
        Func<JsonElement, (JsonElement Rows, int Total)> readPage,
        Func<JsonElement, SearchDocument> readRow, bool? hasMore = null)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var (rows, total) = readPage(json.RootElement);
            if (rows.GetArrayLength() > PageSize || total < rows.GetArrayLength())
            {
                throw Changed();
            }
            return new SearchPage(rows.EnumerateArray().Select(readRow).ToArray(), total, PageSize,
                SearchScope: input.Source, HasMore: hasMore);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }

    internal static string Field(JsonElement row, string key)
    {
        if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty(key, out var field))
        {
            return "";
        }
        var value = (field.ValueKind switch
        {
            JsonValueKind.String => field.GetString(),
            JsonValueKind.Number => field.GetRawText(),
            _ => null
        })?.Trim() ?? "";
        return value[..Math.Min(value.Length, 200)];
    }

    internal static string NumericId(JsonElement row, string key)
    {
        var id = Field(row, key);
        return id.Length is >= 1 and <= 20 && id.All(char.IsAsciiDigit) ? id : throw Changed();
    }

    internal static string Number(JsonElement row, string year, string order) =>
        int.TryParse(Field(row, year), NumberStyles.None, CultureInfo.InvariantCulture, out var y) &&
        int.TryParse(Field(row, order), NumberStyles.None, CultureInfo.InvariantCulture, out var n) &&
        y is >= 1800 and <= 2200 && n > 0 ? FormattableString.Invariant($"{y}/{n}") : "";

    internal static ResearchFailure Changed() => new("source-changed", "Karar portalı beklenen arama yanıtını döndürmedi.");
}
