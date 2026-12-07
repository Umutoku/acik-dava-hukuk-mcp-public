using System.Globalization;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal enum IloTreatyAction { Ratification, Denunciation }

internal static class IloUnTreatyRecords
{
    private const string Country = "Turkey";
    private const string RatificationScope = "official-ilo-unts-ratification-record";
    private const string DenunciationScope = "official-ilo-unts-denunciation-record";
    private const string Publisher = "United Nations Treaty Collection";
    private const string Submitter = "International Labour Organisation";
    private const string Depositary = "Director-General of the International Labour Office";
    private const string Ratification = "Ratification";
    private const string Denunciation = "Denunciation";
    private const string DayFormat = "dd/MM/yyyy";
    private const string Convention29Title = "Convention (No. 29) concerning forced or compulsory labour, as modified by the Final Articles Revision Convention, 1946";
    private const string Convention58Title = "Convention (No. 58) fixing the minimum age for the admission of children to employment at sea (revised 1936), as modified by the Final Articles Revision Convention, 1946";
    private const string Convention59Title = "Convention (No. 59) fixing the minimum age for admission of children to industrial employment (revised 1937), as modified by the Final Articles Revision Convention, 1946";
    private const string Convention87Title = "Convention (No. 87) concerning freedom of association and protection of the right to organise";
    private const string Convention98Title = "Convention (No. 98) concerning the application of the principles of the right to organise and to bargain collectively, as modified by the Final Articles Revision Convention, 1961";
    private const string Convention100Title = "Convention (No. 100) concerning equal remuneration for men and women workers for work of equal value";
    private const string Convention105Title = "Convention (No. 105) concerning the Abolition of Forced Labour";
    private const string Convention111Title = "Convention (No. 111) concerning discrimination in respect of employment and occupation";
    private const string Convention138Title = "Convention (No. 138) concerning Minimum Age for Admission to Employment";
    private const string Convention155Title = "Convention (No. 155) concerning Occupational Safety and Health and the Working Environment";
    private const string Convention182Title = "Convention (No. 182) concerning the Prohibition and Immediate Action for the Elimination of the Worst Forms of Child Labour";
    private const string Convention187Title = "Convention (No. 187) concerning the Promotional Framework for Occupational Safety and Health";
    private static readonly string[] ActionHeaders = ["Participant", "Action", "Date of Notification/Deposit", "Date of Effect"];

    internal static Instrument? Lookup(string identity) => identity.ToUpperInvariant() switch
    {
        "C029" => new("C029", "612", "08000002801611d8", Convention29Title),
        "C058" => new("C058", "635", "0800000280161f39", Convention58Title, HasDenunciation: true),
        "C059" => new("C059", "636", "080000028015c9a1", Convention59Title, HasDenunciation: true),
        "C087" => new("C087", "881", "080000028015a947", Convention87Title),
        "C098" => new("C098", "1341", "080000028015565a", Convention98Title),
        "C100" => new("C100", "2181", "080000028014f5a2", Convention100Title),
        "C105" => new("C105", "4648", "080000028013ec56", Convention105Title),
        "C111" => new("C111", "5181", "080000028013b03f", Convention111Title),
        "C138" => new("C138", "14862", "0800000280101b85", Convention138Title),
        "C155" => new("C155", "22345", "08000002800dbe0a", Convention155Title),
        "C182" => new("C182", "37245", "080000028008ccbd", Convention182Title),
        "C187" => new("C187", "45739", "0800000280064dd8", Convention187Title),
        _ => null
    };

    internal static TreatyStatusLocator? Locate(string source, string query)
    {
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        if (parts is [var number] && Lookup(number) is { } instrument)
            return new(source, instrument.Identity, Country, instrument.Address);
        if (parts is [var code, var action] && action.Equals(Denunciation, StringComparison.OrdinalIgnoreCase) &&
            Lookup(code) is { HasDenunciation: true } denounced)
            return new(source, denounced.Identity, Country, denounced.Address, IloTreatyAction.Denunciation);
        return null;
    }

    internal static string SearchScope(IloTreatyAction action) =>
        action == IloTreatyAction.Denunciation ? DenunciationScope : RatificationScope;

    internal static SearchDocument? Read(byte[] bytes, TreatyStatusLocator locator, DateTimeOffset retrievedAt)
    {
        var instrument = Lookup(locator.Identity) ?? throw TreatyStatusRecords.Changed();
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var documentRows = page.QuerySelectorAll("tr").Select(Cells).ToArray();
        if (Field(documentRows, "Registration Number") != instrument.RegistrationNumber ||
            !Field(documentRows, "Title").Equals(instrument.Title, StringComparison.OrdinalIgnoreCase) ||
            Field(documentRows, "Submitter") != Submitter || Field(documentRows, "Depositary") != Depositary)
            throw TreatyStatusRecords.Changed();

        var tables = page.QuerySelectorAll("table")
            .Where(table => Rows(table).Any(row => row.SequenceEqual(ActionHeaders)))
            .Take(2).ToArray();
        if (tables is not [var table])
            throw TreatyStatusRecords.Changed();
        var rows = Rows(table).ToArray();
        if (rows.Length < 2)
            throw TreatyStatusRecords.Changed();
        var isDenunciation = locator.IloAction == IloTreatyAction.Denunciation;
        var expectedAction = isDenunciation ? Denunciation : Ratification;
        var matches = rows.Where(row => row.Length >= 2 && TreatyStatusRecords.SameCountry(locator.Country, row[0]) && row[1] == expectedAction)
            .Take(2).ToArray();
        if (matches.Length == 0)
            return null;
        if (matches is not [[var participant, _, var publishedDeposit, var publishedEffect]] ||
            !DateOnly.TryParseExact(publishedDeposit, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var deposit) ||
            !DateOnly.TryParseExact(publishedEffect, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var effect) || effect < deposit)
            throw TreatyStatusRecords.Changed();

        var depositDate = TreatyStatusRecords.Iso(deposit);
        var details = new Dictionary<string, string>
        {
            ["proof"] = SearchScope(locator.IloAction),
            ["conventionNumber"] = instrument.Identity,
            ["unRegistrationNumber"] = instrument.RegistrationNumber,
            ["instrumentDate"] = depositDate,
            ["instrumentDateKind"] = "notification-or-deposit",
            ["instrumentType"] = isDenunciation ? "denunciation" : "ratification",
            [isDenunciation ? "countryDenunciationEffectiveOn" : "countryEntryIntoForce"] = TreatyStatusRecords.Iso(effect),
            ["depositary"] = Depositary,
            ["recordScope"] = "historical-registration"
        };
        var document = TreatyStatusRecords.Document(locator, instrument.Title, participant, Publisher, depositDate, details, retrievedAt);
        return isDenunciation ? document with { Id = document.Id + ":denunciation" } : document;
    }

    private static IEnumerable<string[]> Rows(IElement table) => table.QuerySelectorAll("tr")
        .Where(row => row.Closest("table") == table).Select(Cells);

    private static string[] Cells(IElement row) => row.Children.Where(cell => cell.LocalName is "th" or "td")
        .Select(TreatyStatusRecords.Text).ToArray();

    private static string Field(IEnumerable<string[]> rows, string label) => rows
        .Where(row => row.Length == 2 && row[0] == label).Take(2).ToArray() is [[_, var value]]
        ? value : throw TreatyStatusRecords.Changed();

    internal sealed record Instrument(string Identity, string RegistrationNumber, string RegistryId, string Title,
        bool HasDenunciation = false)
    {
        private const string DetailsUrl = "https://" + OfficialBudgetHosts.UnTreaties + "/Pages/showDetails.aspx?clang=_en&objid=";
        internal Uri Address => new(DetailsUrl + RegistryId);
    }
}
