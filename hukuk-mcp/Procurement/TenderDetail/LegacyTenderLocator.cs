namespace AcikDava.HukukMcp;

internal sealed record LegacyTenderLocator(string Registration, string AuthorityId, string TenderId)
{
    internal const string DetailPage = ProcurementSources.Archive + "/EKAP/Ortak/BirBakistaIhale.aspx";
    private const int IdLength = 64;

    internal Uri Address => new($"{DetailPage}?IdareId={AuthorityId}&IhaleId={TenderId}");

    internal static LegacyTenderLocator? Parse(string query)
    {
        if (query.Length > 160 || query.Any(char.IsControl) ||
            query.Split('|', StringSplitOptions.TrimEntries) is not [var registration, var authority, var tender] ||
            !ProcurementSearchClient.RegistrationNumber().IsMatch(registration) || !IsPublisherId(authority) || !IsPublisherId(tender))
            return null;

        return new(registration, authority.ToLowerInvariant(), tender.ToLowerInvariant());
    }

    private static bool IsPublisherId(string value) => value.Length == IdLength && value.All(char.IsAsciiHexDigit);
}
