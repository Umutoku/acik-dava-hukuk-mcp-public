using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record DecisionReadRequest(string Id, int Offset)
{
    internal const string ApprovalFlag = "--approve-read";

    internal static bool ValidId(string? value) => value is not null && SourceOf(value) is not null;

    internal static bool IsBedestenId(string? value) => value is not null && SourceOf(value) == BedestenSource.Id;

    internal static string? SourceOf(string id)
    {
        var separator = id.IndexOf(':');
        if (separator <= 0)
            return null;
        var prefix = id[..separator];
        var identifier = id.AsSpan(separator + 1);
        return prefix switch
        {
            PortalJudgmentReader.Sayistay when identifier.Length is >= 1 and <= 12 && AllDigits(identifier) => prefix,
            PortalJudgmentReader.Dispute when PortalJudgmentReader.IsDisputeKey(identifier.ToString()) => prefix,
            BedestenSource.Id or CourtDecisionSources.CouncilOfState or CourtDecisionSources.UyapPrecedent
                when identifier.Length is >= 1 and <= 20 && AllDigits(identifier) => prefix,
            CourtDecisionSources.CourtOfCassation or CourtDecisionSources.AymNorm or CourtDecisionSources.AymIndividual
                when identifier.Length == 36 && Guid.TryParseExact(identifier, "D", out _) => prefix,
            _ => null
        };
    }

    private static bool AllDigits(ReadOnlySpan<char> value)
    {
        foreach (var character in value)
            if (!char.IsAsciiDigit(character))
                return false;
        return true;
    }

    internal static DecisionReadRequest Parse(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw Invalid();
        }

        string? id = null;
        int? offset = null;
        foreach (var property in value.EnumerateObject())
        {
            switch (property.Name)
            {
                case "id" when id is null && property.Value.ValueKind == JsonValueKind.String:
                    id = property.Value.GetString();
                    break;
                case "offset" when offset is null && property.Value.ValueKind == JsonValueKind.Number &&
                    property.Value.TryGetInt32(out var number) && number is >= 0 and <= DocumentText.MaximumLength:
                    offset = number;
                    break;
                default:
                    throw Invalid();
            }
        }

        return ValidId(id) ? new(id!, offset ?? 0) : throw Invalid();
    }

    private static ResearchFailure Invalid() => new("invalid-parameters", ResearchMessages.Get(ResearchMessages.CourtDecisionInput));
}
