namespace AcikDava.HukukMcp;

internal sealed record OfficialPublicDocument(
    string Title,
    string Kind,
    string Number,
    string Date,
    string Language,
    string Coverage,
    string Preview,
    string? SourceUrl = null,
    string? Doi = null,
    string? Eli = null,
    string? Ecli = null,
    string? Celex = null,
    string? CaseUrl = null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? Details { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ResearchToolHandoff? NextAction { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public System.Text.Json.JsonElement? CitationVerifyArguments { get; init; }
}
