using System.Globalization;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal sealed record TreatyStatusLocator(string Source, string Identity, string Country, Uri Address,
    IloTreatyAction IloAction = IloTreatyAction.Ratification);

internal static class TreatyStatusRecords
{
    internal const string Scope = "official-treaty-participant-status";
    private const string IsoDay = "yyyy-MM-dd";

    internal static bool SameCountry(string expected, string actual) =>
        expected.Equals(actual, StringComparison.OrdinalIgnoreCase) ||
        IsTurkey(expected) && IsTurkey(actual);

    internal static string Text(IElement? node) =>
        RegulatorPublicationMarkup.Compact(node?.TextContent ?? "");

    internal static string EnglishDate(string value)
    {
        if (value.Length == 0) return "";
        return DateOnly.TryParseExact(value, ["d MMM yyyy", "d MMMM yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var day)
            ? Iso(day) : throw Changed();
    }

    internal static string Iso(DateOnly day) => day.ToString(IsoDay, CultureInfo.InvariantCulture);

    internal static void Set(Dictionary<string, string> details, string key, string value)
    {
        if (value.Length > 0) details[key] = value;
    }

    internal static SearchDocument Document(
        TreatyStatusLocator locator, string title, string country, string publisher, string date,
        Dictionary<string, string> details, DateTimeOffset retrievedAt)
    {
        details["documentKind"] = "treaty-participant-status";
        details["country"] = country;
        details["scopeNote"] = ResearchMessages.Get(ResearchMessages.TreatyStatusScope);
        if (IsTurkey(country)) details["countryCode"] = "TUR";
        return new($"{locator.Source}:{locator.Identity}:{Uri.EscapeDataString(country)}", locator.Source,
            title, locator.Address.AbsoluteUri, publisher, locator.Identity, "", date, retrievedAt)
        { Details = details };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.TreatyStatusResponse));

    private static bool IsTurkey(string value) => value.Equals("Turkey", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("Türkiye", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("Turkiye", StringComparison.OrdinalIgnoreCase) ||
        value.Equals("TUR", StringComparison.OrdinalIgnoreCase);
}
