namespace AcikDava.HukukMcp;

internal sealed record SearchDocument(
    string Id, string Source, string Title, string Url, string Court, string EsasNo,
    string KararNo, string DecisionDate, DateTimeOffset RetrievedAt, string Sha256 = "",
    string Text = "", string State = "metadata", int Version = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? LegislationType { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string>? Details { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ResearchToolHandoff? NextAction { get; init; }
}
