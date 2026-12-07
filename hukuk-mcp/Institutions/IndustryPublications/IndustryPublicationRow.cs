using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record IndustryPublicationRow(string Series, string Number, DateOnly? Date, string Title, Uri Address)
{
    internal string? FileType { get; init; }
    internal long? FileSize { get; init; }
    internal string? RecordId { get; init; }
    internal string? ApplicationNumber { get; init; }
    internal DateOnly? ListedDate { get; init; }
    internal string? PublicationDateProof { get; init; }
    internal string? Status { get; init; }
    internal string IsoDate => Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
}

internal static class IndustryPublicationDate
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    internal static bool TryRead(string value, out DateOnly day) =>
        RegulatorPublicationMarkup.TryDay(value, out day) ||
        DateOnly.TryParseExact(value, ["d MMMM yyyy", "dd MMMM yyyy"], Turkish, DateTimeStyles.None, out day) &&
        day.Year is >= 1900 and <= 2200;
}
