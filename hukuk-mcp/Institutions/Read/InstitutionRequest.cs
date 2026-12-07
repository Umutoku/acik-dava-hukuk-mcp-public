using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record InstitutionRequest(string Source, string Identifier)
{
    internal const string ArticleTool = "public_article_metadata";
    internal const string EuTool = "public_eu_legislation_metadata";
    internal const string CourtTool = "public_court_metadata";
    internal const string PreviewTool = "public_official_preview";

    internal static bool IsTool(string? name) => name is ArticleTool or EuTool or CourtTool or PreviewTool;

    internal static InstitutionRequest Parse(string tool, JsonElement arguments)
    {
        var fields = Fields(arguments);
        return tool switch
        {
            ArticleTool when fields.Count == 1 && fields.TryGetValue("articleId", out var article)
                => Validate("dergipark", article),
            EuTool when fields.Count == 1 && fields.TryGetValue("identifier", out var law)
                => Validate("eurlex", law),
            CourtTool when fields.Count == 2 && fields.TryGetValue("source", out var court) &&
                court is "hudoc-metadata" or "infocuria" && fields.TryGetValue("identifier", out var citation)
                => Validate(court, citation),
            PreviewTool when fields.Count == 2 && fields.TryGetValue("source", out var source) &&
                source is "hudoc" or "kvkk" or "competition" or "tbmm" or "tcmb-rates" or ProcurementSources.DecisionCopy &&
                fields.TryGetValue("identifier", out var document)
                => Validate(source, document),
            _ => throw Invalid()
        };
    }

    internal static InstitutionRequest Approval(JsonElement arguments)
    {
        var fields = Fields(arguments);
        return fields.Count == 2 && fields.TryGetValue("source", out var source) &&
            fields.TryGetValue("identifier", out var identifier)
            ? Validate(source, identifier) : throw Invalid();
    }

    private static InstitutionRequest Validate(string source, string id)
    {
        if (source is "competition" or "tbmm" && Guid.TryParseExact(id, "D", out var number))
        {
            id = number.ToString("D");
        }

        try
        {
            _ = OfficialInstitutionAddresses.OfficialPublicUrl(source, id);
        }
        catch (ArgumentException)
        {
            throw Invalid();
        }
        return new(source, source == ProcurementSources.DecisionCopy ? id.ToLowerInvariant() : id);
    }

    private static Dictionary<string, string> Fields(JsonElement arguments)
    {
        if (arguments.ValueKind != JsonValueKind.Object)
        {
            throw Invalid();
        }
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in arguments.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.String ||
                property.Value.GetString() is not { Length: >= 1 and <= ProcurementSources.DecisionCopyIdLength } value ||
                !fields.TryAdd(property.Name, value))
            {
                throw Invalid();
            }
        }
        return fields;
    }

    private static ResearchFailure Invalid() => new("invalid-parameters", "Kaynak ve kamu belge kimliği geçersiz.");
}
