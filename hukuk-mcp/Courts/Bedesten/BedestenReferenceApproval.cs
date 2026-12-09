using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record BedestenReferenceApproval(string Id, string Court, string EsasNo, string KararNo, string Date)
{
    internal const string Flag = "--approve-bedesten-reference";

    internal static BedestenReferenceApproval Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new ArgumentException();

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            if (property.Name is not ("id" or "court" or "esasNo" or "kararNo" or "date") ||
                property.Value.ValueKind != JsonValueKind.String ||
                !fields.TryAdd(property.Name, property.Value.GetString()!))
                throw new ArgumentException();
        }

        if (fields.Count != 5 ||
            !DecisionReadRequest.IsBedestenId(fields["id"]) ||
            !SearchRequest.IsPublicQuery(fields["court"]) || fields["court"].Length > 100 ||
            !CourtPortalSearchClient.IsCitation(fields["esasNo"]) ||
            !CourtPortalSearchClient.IsCitation(fields["kararNo"]) ||
            !SearchRequest.TryDate(fields["date"], out _))
            throw new ArgumentException();

        return new(fields["id"], fields["court"], fields["esasNo"], fields["kararNo"], fields["date"]);
    }

    internal SearchDocument Document(DateTimeOffset now) => new(
        Id, BedestenSource.Id, $"{Court} · E. {EsasNo} / K. {KararNo}",
        BedestenSource.DecisionPortal + Id[(BedestenSource.Id.Length + 1)..], Court, EsasNo, KararNo, Date, now);
}
