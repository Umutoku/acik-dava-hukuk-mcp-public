using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record OfficialSource(
    string Id,
    string Name,
    string Url,
    string Kind,
    string Access,
    string Filters,
    string Reuse,
    string StandaloneAccess,
    string? TextAvailability = null,
    string? Verification = null,
    string? HistoricalCoverage = null)
{
    internal static OfficialSource[] ReadCatalog()
    {
        using var stream = typeof(OfficialSource).Assembly.GetManifestResourceStream("OfficialSources")
            ?? throw new InvalidDataException("Paket içi kaynak kataloğu bulunamadı.");
        var sources = JsonSerializer.Deserialize<OfficialSource[]>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidDataException("Resmî kaynak kataloğu okunamadı.");
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        if (sources.Length == 0 || sources.Any(source =>
            string.IsNullOrWhiteSpace(source.Id) || !identifiers.Add(source.Id) ||
            !Uri.TryCreate(source.Url, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length != 0 ||
            source.StandaloneAccess is not ("catalog-only" or "approved-search" or "approved-identifier")))
            throw new InvalidDataException("Resmî kaynak kataloğu geçersiz.");
        return sources;
    }
}
