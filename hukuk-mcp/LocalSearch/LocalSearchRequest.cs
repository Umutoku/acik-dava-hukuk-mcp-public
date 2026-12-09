using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record LocalSearchRequest(string Query, string Mode = LocalSearchRequest.Lexical,
    int Limit = LocalSearchRequest.DefaultLimit, string? SourceLabel = null, string? Sha256 = null, int? Page = null,
    LocalBulletinRange? Bulletin = null)
{
    internal const string Tool = "public_local_search";
    internal const string PrivateCommand = "private-local-search";
    internal const string PublicManifestFlag = "--public-index-manifest";
    internal const string Lexical = "lexical";
    internal const string Vector = "vector";
    internal const string Exact = "exact";
    private const int DefaultLimit = 5;
    private const int MaximumLimit = 10;
    internal const int MaximumPage = 600;
    private static readonly Regex WordPattern = new(@"[\p{L}\p{Nd}]+", RegexOptions.CultureInvariant);

    internal static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    internal static LocalSearchRequest Parse(JsonElement input, bool allowBulletin = false)
    {
        if (input.ValueKind != JsonValueKind.Object || input.EnumerateObject().Any(field => field.Value.ValueKind == JsonValueKind.Null))
            throw Invalid();
        try
        {
            var request = input.Deserialize<LocalSearchRequest>(Wire);
            if (request is null || !SafeText(request.Query, 240) || request.Mode is not (Lexical or Vector or Exact) ||
                request.Limit is < 1 or > MaximumLimit || request.SourceLabel is not null && !SafeText(request.SourceLabel, 80) ||
                request.Sha256 is not null && !LocalEvidenceFile.IsLowerSha256(request.Sha256.ToLowerInvariant()) ||
                request.Page is not null && (request.Mode != Exact || request.Page is < 1 or > MaximumPage) ||
                request.Bulletin is not null && (!allowBulletin || !request.Bulletin.IsValidFor(request)) ||
                Terms(request.Query).Length == 0)
                throw Invalid();
            return request;
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    internal static bool SafeText(string? value, int maxLength) =>
        value is { Length: > 0 } && value.Length <= maxLength &&
        !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);

    internal static string[] Terms(string text) =>
        WordPattern.Matches(SearchText.FoldTurkish(text)).Select(match => match.Value).ToArray();

    internal static ResearchFailure Invalid() => new("invalid-parameters", ResearchMessages.Get(ResearchMessages.LocalIndexQuery));
}
