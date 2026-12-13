using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record CitationRequest(CitationClaim[] Claims, CitationLink[]? Links = null)
{
    internal const string Tool = "public_citation_verify";
    internal const string Decision = "decision";
    internal const string Statute = "statute";
    internal const string EurLex = "eurlex";
    internal const string InfoCuria = "infocuria";
    internal const string Sha256Pattern = @"\A[0-9a-fA-F]{64}\z";
    private const int MaximumClaims = 6;
    private const int MaximumLinks = 20;

    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static CitationRequest Parse(JsonElement input)
    {
        CheckObject(input);
        var request = input.Deserialize<CitationRequest>(Wire);
        if (request?.Claims is not { Length: >= 1 and <= MaximumClaims } claims ||
            request.Links is { Length: > MaximumLinks })
            throw Invalid();

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in claims)
        {
            if (claim is null || !Key(claim.Key) || !keys.Add(claim.Key) || !Valid(claim))
                throw Invalid();
        }

        if (request.Links is { } links &&
            (links.Any(link => link is null || !keys.Contains(link.From) || !keys.Contains(link.To)) ||
             links.Distinct().Count() != links.Length))
            throw Invalid();
        return request;
    }

    internal static bool Valid(CitationClaim claim)
    {
        if (claim.Identifier is not { Length: >= 1 and <= 160 } id || !ValidEvidence(claim, id))
            return false;

        if (claim.Kind == Decision)
            return DecisionReadRequest.ValidId(id) && claim.Court is { } court && SearchRequest.IsPublicQuery(court) &&
                (DecisionReadRequest.SourceOf(id) == CourtDecisionSources.AymIndividual
                    ? string.IsNullOrEmpty(claim.EsasNo)
                    : CourtPortalSearchClient.IsCitation(claim.EsasNo ?? "")) &&
                CourtPortalSearchClient.IsCitation(claim.KararNo ?? "") &&
                claim.Date is not null && claim.AsOf is null;
        if (claim.Court is not null || claim.EsasNo is not null || claim.KararNo is not null)
            return false;
        if (claim.Kind == Statute)
            return char.IsAsciiDigit(id[0]) && LawQuery.Parse(id) is { Number: not null } law &&
                claim.Date is null && (claim.AsOf is null || law.Article is not null && SearchRequest.TryDate(claim.AsOf, out _));
        if (claim.AsOf is not null)
            return false;
        return claim.Kind switch
        {
            EurLex => EurLexClient.IsEurLexId(EurLexIdentifier(id)),
            InfoCuria => InfoCuriaClient.IsInfoCuriaId(id),
            _ => false
        };
    }

    private static bool ValidEvidence(CitationClaim claim, string id) =>
        SearchRequest.IsPublicQuery(id) &&
        (claim.Passage is not { } passage || SearchRequest.IsPublicQuery(passage) && passage.Trim().Length >= 12) &&
        (claim.Sha256 is not { } hash || Regex.IsMatch(hash, Sha256Pattern)) &&
        (claim.Date is not { } date || SearchRequest.TryDate(date, out _)) &&
        (claim.Language is not { } language || Regex.IsMatch(language, @"\A[A-Z]{3}\z"));

    internal static string EurLexIdentifier(string identifier)
    {
        const string eurLexEli = "https://eur-lex.europa.eu/eli/";
        const string euEli = "https://data.europa.eu/eli/";
        if (identifier.StartsWith(eurLexEli, StringComparison.Ordinal))
            return identifier[eurLexEli.Length..];
        return identifier.StartsWith(euEli, StringComparison.Ordinal) ? identifier[euEli.Length..] : identifier;
    }

    private static bool Key(string? value) => value is { Length: >= 1 and <= 24 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static void CheckObject(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw Invalid();
        var fields = new HashSet<string>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
        {
            if (!fields.Add(field.Name) || field.Value.ValueKind == JsonValueKind.Null)
                throw Invalid();
            if (field.Value.ValueKind == JsonValueKind.Array)
                foreach (var item in field.Value.EnumerateArray())
                    CheckObject(item);
        }
    }

    private static ResearchFailure Invalid() =>
        new("invalid-parameters", ResearchMessages.Get(ResearchMessages.CitationInvalid));
}

internal sealed record CitationClaim(string Key, string Kind, string Identifier,
    string? Court = null, string? EsasNo = null, string? KararNo = null, string? Date = null,
    string? AsOf = null, string? Passage = null, string? Sha256 = null, string? Language = null);

internal sealed record CitationLink(string From, string To);
