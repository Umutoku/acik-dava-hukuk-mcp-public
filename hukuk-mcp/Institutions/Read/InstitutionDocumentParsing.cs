using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class InstitutionDocumentParsing
{
    public static ResearchFailure Unrecognized() => new("source-changed", "Resmî belgenin künye biçimi doğrulanamadı.");

    public static string Date(string text, string[] formats, string culture = "") =>
        DateOnly.TryParseExact(text, formats, CultureInfo.GetCultureInfo(culture), DateTimeStyles.AllowWhiteSpaces, out var date)
            ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : throw Unrecognized();

    public static string Preview(string text) => text[..Math.Min(text.Length, 12000)];

    internal static string SafeCourtTitle(string value)
    {
        var title=value.Trim();
        return title.Length is >0 and <=512 && !title.Any(char.IsControl) ? title : throw Unrecognized();
    }

    internal static OfficialPublicDocument[] CourtMetadataResults(OfficialPublicDocument[] documents) => documents.Length > 0 ?
        documents : throw new ResearchFailure("not-found","Resmî kaynakta eşleşen mahkeme künyesi bulunamadı.");
}
