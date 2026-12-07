using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class BedestenSearchPayload
{
    internal static SearchPage Read(byte[] bytes, string[] types, TimeProvider clock)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var data = json.RootElement.GetProperty("data");
            var rows = data.GetProperty("emsalKararList");
            var total = data.GetProperty("total").GetInt32();
            if (rows.GetArrayLength() > BedestenSource.PageSize || total < rows.GetArrayLength())
            {
                throw Changed();
            }

            var now = clock.GetUtcNow();
            var documents = new List<SearchDocument>();
            foreach (var row in rows.EnumerateArray())
            {
                var identifier = Field(row, "documentId");
                var courtType = row.GetProperty("itemType").GetProperty("name").GetString();
                if (!Regex.IsMatch(identifier, @"\A[0-9]{1,20}\z") || !types.Contains(courtType))
                {
                    throw Changed();
                }

                var source = BedestenSource.SourceFor(courtType);
                var court = Field(row, "birimAdi");
                var docket = Field(row, "esasNo");
                var decision = Field(row, "kararNo");
                documents.Add(new SearchDocument(
                    BedestenSource.Id + ":" + identifier, source, $"{court} · E. {docket} / K. {decision}",
                    BedestenSource.DecisionPortal + identifier,
                    court, docket, decision, Field(row, "kararTarihiStr"), now));
            }

            return new SearchPage(documents, total, BedestenSource.PageSize);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Changed();
        }
    }

    private static string Field(JsonElement row, string key)
    {
        var value = row.TryGetProperty(key, out var item) && item.ValueKind == JsonValueKind.String
            ? item.GetString() ?? ""
            : "";
        return value[..Math.Min(value.Length, 200)];
    }

    private static ResearchFailure Changed() => new("source-changed", "Resmî kaynak beklenen belge veya künye biçimini döndürmedi.");
}
