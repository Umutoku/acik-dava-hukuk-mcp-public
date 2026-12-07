using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class UnTreatyStatusRecords
{
    private const string Origin = "https://" + OfficialBudgetHosts.UnTreaties;
    private const string StatusPath = "/pages/viewdetails.aspx";
    private const string Publisher = "United Nations Treaty Collection";
    private static readonly Dictionary<string, Instrument> Instruments = new(StringComparer.Ordinal)
    {
        ["IV-11"] = new("IV-11", "IV", 4, "11", "Convention on the Rights of the Child"),
        ["X-10"] = new("X-10", "X", 10, "10", "United Nations Convention on Contracts for the International Sale of Goods")
    };

    internal static Instrument? Lookup(string identity) => Instruments.GetValueOrDefault(identity);

    internal static SearchDocument? Read(byte[] bytes, TreatyStatusLocator locator, DateTimeOffset retrievedAt)
    {
        var instrument = Lookup(locator.Identity) ?? throw TreatyStatusRecords.Changed();
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var header = page.QuerySelector("#headerbox");
        var chapter = TreatyStatusRecords.Text(header?.QuerySelector("div[id$='_tcHead']"));
        var title = TreatyStatusRecords.Text(header?.QuerySelector("div[id$='_tcTreaty']"));
        var table = page.QuerySelector("#participants table[id$='_tblgrid']");
        var columnNames = table?.QuerySelectorAll("tr.thead-one > td");
        if (!chapter.Equals($"CHAPTER {instrument.Chapter}", StringComparison.Ordinal) ||
            !title.Equals($"{instrument.Ordinal}. {instrument.Title}", StringComparison.OrdinalIgnoreCase) ||
            columnNames is not { Length: 3 } ||
            TreatyStatusRecords.Text(columnNames[0]) != "Participant" ||
            TreatyStatusRecords.Text(columnNames[1]) != "Signature" ||
            !TreatyStatusRecords.Text(columnNames[2]).StartsWith("Ratification, Acceptance", StringComparison.Ordinal))
            throw TreatyStatusRecords.Changed();

        var rows = table!.QuerySelectorAll("tr:not(.thead-one)");
        if (rows.Length == 0) throw TreatyStatusRecords.Changed();
        var matches = rows.Select(row => row.QuerySelectorAll(":scope > td"))
            .Where(cells => cells.Length > 0 && TreatyStatusRecords.SameCountry(locator.Country, WithoutNotes(cells[0])))
            .Take(2).ToArray();
        if (matches.Length == 0) return null;
        if (matches is not [var values] || values.Length is < 3 or > 4)
            throw TreatyStatusRecords.Changed();

        var country = WithoutNotes(values[0]);
        var signature = TreatyStatusRecords.EnglishDate(WithoutNotes(values[1]));
        var (instrumentDate, instrumentType) = Action(WithoutNotes(values[2]));
        if (signature.Length == 0 && instrumentDate.Length == 0)
            throw TreatyStatusRecords.Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-un-depositary-status",
            ["instrumentId"] = locator.Identity
        };
        TreatyStatusRecords.Set(details, "signatureDate", signature);
        TreatyStatusRecords.Set(details, "instrumentDate", instrumentDate);
        TreatyStatusRecords.Set(details, "instrumentType", instrumentType);

        var entry = TreatyStatusRecords.Text(header?.QuerySelector("div[id$='_rptEIF_ctl00_tcText']"));
        var entryDate = DatePrefix().Match(entry);
        if (entryDate.Success)
            TreatyStatusRecords.Set(details, "globalEntryIntoForce", TreatyStatusRecords.EnglishDate(entryDate.Value));
        var stamp = StatusDate().Match(TreatyStatusRecords.Text(header?.QuerySelector("div[id$='_div3']")));
        if (stamp.Success && DateOnly.TryParseExact(stamp.Groups["day"].Value, "dd-MM-yyyy",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var statusDay))
            details["publisherStatusDate"] = TreatyStatusRecords.Iso(statusDay);

        AddDeclarations(page, locator.Address, country, details);
        return TreatyStatusRecords.Document(locator, instrument.Title, country, Publisher,
            instrumentDate.Length > 0 ? instrumentDate : signature, details, retrievedAt);
    }

    private static (string Date, string Type) Action(string value)
    {
        if (value.Length == 0) return ("", "");
        var parts = InstrumentDate().Match(value);
        if (!parts.Success) throw TreatyStatusRecords.Changed();
        return (TreatyStatusRecords.EnglishDate(parts.Groups["day"].Value), parts.Groups["type"].Value switch
        {
            "A" => "acceptance",
            "a" => "accession",
            "d" => "succession",
            _ => "ratification"
        });
    }

    private static void AddDeclarations(IParentNode page, Uri address, string country, Dictionary<string, string> details)
    {
        var declarations = page.QuerySelector("table[id$='_dgDec']");
        var matches = declarations?.QuerySelectorAll("div[id$='_divParticipant']")
            .Where(node => TreatyStatusRecords.SameCountry(country, WithoutNotes(node)))
            .Take(2).ToArray();
        if (matches is not [var participant] || participant.Id is not { } id || !NoteId().IsMatch(id) ||
            participant.NextElementSibling is not { } text || text.Id?.EndsWith("_divText", StringComparison.Ordinal) != true)
            return;

        var label = TreatyStatusRecords.Text(text.QuerySelector("i"));
        details["declarationsAndReservationsUrl"] = new UriBuilder(address) { Fragment = id }.Uri.AbsoluteUri;
        if (label.StartsWith("Reservation", StringComparison.OrdinalIgnoreCase))
            details["publishedNoteType"] = "reservation";
        else if (label.StartsWith("Declaration", StringComparison.OrdinalIgnoreCase))
            details["publishedNoteType"] = "declaration";
    }

    private static string WithoutNotes(IElement node)
    {
        var copy = (IElement)node.Clone(true);
        foreach (var note in copy.QuerySelectorAll("sup, superscript"))
            note.Remove();
        return TreatyStatusRecords.Text(copy);
    }

    internal sealed record Instrument(string Identity, string Chapter, int ChapterNumber, string Ordinal, string Title)
    {
        internal Uri Address => new($"{Origin}{StatusPath}?chapter={ChapterNumber.ToString(CultureInfo.InvariantCulture)}" +
            $"&mtdsg_no={Identity.ToLowerInvariant()}&src=treaty");
    }

    [GeneratedRegex(@"\A[0-9]{1,2} [A-Za-z]{3,9} [0-9]{4}(?=,|\s|\z)",
        RegexOptions.CultureInvariant)]
    private static partial Regex DatePrefix();

    [GeneratedRegex(@"\A(?<day>[0-9]{1,2} [A-Za-z]{3,9} [0-9]{4})(?: (?<type>A|a|d))?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex InstrumentDate();

    [GeneratedRegex(@"\ASTATUS AS AT\s*:\s*(?<day>[0-9]{2}-[0-9]{2}-[0-9]{4})",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex StatusDate();

    [GeneratedRegex(@"\Actl00_[A-Za-z0-9_]{1,120}_dgDec_ctl[0-9]{1,3}_divParticipant\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NoteId();
}
