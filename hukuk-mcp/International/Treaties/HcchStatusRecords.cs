using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class HcchStatusRecords
{
    private const string Origin = "https://" + OfficialBudgetHosts.Hcch;
    private const string StatusPath = "/en/instruments/conventions/status-table";
    private const string NotificationPath = StatusPath + "/notifications/";
    private const string AcceptancePath = StatusPath + "/acceptances/";
    private const string Publisher = "Hague Conference on Private International Law";
    private static readonly string[] Months = ["I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII"];

    internal static Uri Address(string identity) => new(Origin + StatusPath + "?cid=" + identity);

    internal static SearchDocument? Read(byte[] bytes, TreatyStatusLocator locator, DateTimeOffset retrievedAt)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        VerifyCanonical(page, locator);
        var (titleMatch, table) = ReadTable(page);
        var values = FindCountry(table, locator.Country);
        if (values is null)
            return null;

        var country = TreatyStatusRecords.Text(values[0]);
        var signature = Date(TreatyStatusRecords.Text(values[1]));
        var instrumentDate = Date(TreatyStatusRecords.Text(values[2]));
        var instrumentType = TreatyStatusRecords.Text(values[3]);
        var countryEntry = Date(TreatyStatusRecords.Text(values[4]));
        if (signature.Length == 0 && instrumentDate.Length == 0 ||
            instrumentType is not ("" or "R" or "A" or "A*" or "AEU" or "AEU*" or "A**" or "C" or "Su" or "Den"))
            throw TreatyStatusRecords.Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-hcch-country-status",
            ["instrumentId"] = locator.Identity,
            ["conventionNumber"] = titleMatch.Groups["number"].Value
        };
        TreatyStatusRecords.Set(details, "signatureDate", signature);
        TreatyStatusRecords.Set(details, "instrumentDate", instrumentDate);
        TreatyStatusRecords.Set(details, "instrumentCode", instrumentType);
        TreatyStatusRecords.Set(details, "instrumentType", InstrumentType(instrumentType));
        if (instrumentType != "Den")
            TreatyStatusRecords.Set(details, "countryEntryIntoForce", countryEntry);
        AddTableDates(page, details);

        AddLink(details, locator.Address, values[7], NotificationPath, NotificationQuery(), "notificationsUrl");
        var references = RegulatorPublicationMarkup.Compact(values[7].GetAttribute("title") ?? "");
        if (details.ContainsKey("notificationsUrl") && references.Length is > 0 and <= 240)
            details["notificationReferences"] = references;
        AddLink(details, locator.Address, values[3], AcceptancePath, AcceptanceQuery(), "accessionAcceptancesUrl");
        return TreatyStatusRecords.Document(locator, titleMatch.Groups["title"].Value, country,
            Publisher, instrumentDate.Length > 0 ? instrumentDate : signature, details, retrievedAt);
    }

    private static void VerifyCanonical(IDocument page, TreatyStatusLocator locator)
    {
        var canonical = page.QuerySelector("link[rel=canonical]")?.GetAttribute("href");
        if (!Uri.TryCreate(canonical, UriKind.Absolute, out var identity) ||
            !SameOrigin(identity, locator.Address) ||
            identity.AbsolutePath.TrimEnd('/') != StatusPath ||
            identity.Query != locator.Address.Query)
            throw TreatyStatusRecords.Changed();
    }

    private static (Match Title, IElement Table) ReadTable(IDocument page)
    {
        var title = TreatyStatusRecords.Text(page.QuerySelector("#maincontent h2"));
        var titleMatch = Title().Match(title);
        var table = page.QuerySelector("#maincontent table.tablesorter");
        var headers = table?.QuerySelectorAll("thead th");
        if (!titleMatch.Success || headers is not { Length: 8 } ||
            TreatyStatusRecords.Text(headers[0]) != "Contracting Party" ||
            headers[1].GetAttribute("title") != "Signature" ||
            headers[2].GetAttribute("title") != "Ratification or Accession" ||
            headers[4].GetAttribute("title") != "Entry into force" ||
            TreatyStatusRecords.Text(headers[7]).StartsWith("Res/D/N", StringComparison.Ordinal) is false)
            throw TreatyStatusRecords.Changed();
        return (titleMatch, table!);
    }

    private static IHtmlCollection<IElement>? FindCountry(IElement table, string country)
    {
        var rows = table.QuerySelectorAll("tbody tr");
        if (rows.Length == 0) throw TreatyStatusRecords.Changed();
        var matched = rows.Select(row => row.QuerySelectorAll(":scope > td"))
            .Where(cells => cells.Length > 0 && TreatyStatusRecords.SameCountry(country, TreatyStatusRecords.Text(cells[0])))
            .Take(2).ToArray();
        if (matched.Length == 0) return null;
        if (matched is not [var values] || values.Length != 8)
            throw TreatyStatusRecords.Changed();
        return values;
    }

    private static void AddTableDates(IDocument page, Dictionary<string, string> details)
    {
        var global = page.QuerySelectorAll("#maincontent > p")
            .Select(TreatyStatusRecords.Text)
            .Select(line => Entry().Match(line))
            .FirstOrDefault(match => match.Success);
        if (global is not null)
            TreatyStatusRecords.Set(details, "globalEntryIntoForce", Date(global.Groups["date"].Value));
        var publishedUpdate = page.QuerySelectorAll("#maincontent > p")
            .Select(TreatyStatusRecords.Text).Select(line => Updated().Match(line))
            .FirstOrDefault(match => match.Success);
        if (publishedUpdate is not null)
            TreatyStatusRecords.Set(details, "publisherTableLastUpdate", Date(publishedUpdate.Groups["date"].Value));
    }

    private static string InstrumentType(string code) => code switch
    {
        "R" => "ratification",
        "A" => "accession",
        "A*" => "accession-requiring-acceptance",
        "AEU" => "eu-accession",
        "AEU*" => "bound-by-eu-accession",
        "A**" => "objection",
        "C" => "continuation",
        "Su" => "succession",
        "Den" => "denunciation",
        _ => ""
    };

    private static void AddLink(Dictionary<string, string> details, Uri origin, IElement cell, string path, Regex query, string key)
    {
        var href = cell.QuerySelector("a[href]")?.GetAttribute("href");
        if (Uri.TryCreate(origin, href, out var target) && SameOrigin(target, origin) &&
            target.AbsolutePath == path && query.IsMatch(target.Query))
            details[key] = target.AbsoluteUri;
    }

    private static bool SameOrigin(Uri value, Uri origin) =>
        value.Scheme == Uri.UriSchemeHttps && value.IdnHost == origin.IdnHost && value.IsDefaultPort &&
        value.UserInfo.Length == 0 && value.Fragment.Length == 0;

    private static string Date(string value)
    {
        if (value.Length == 0) return "";
        if (value.Split('-') is not [var day, var month, var year] ||
            !int.TryParse(day, NumberStyles.None, CultureInfo.InvariantCulture, out var d) ||
            !int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var y))
            throw TreatyStatusRecords.Changed();
        var m = Array.IndexOf(Months, month) + 1;
        if (!DateOnly.TryParseExact(FormattableString.Invariant($"{y:D4}-{m:D2}-{d:D2}"), "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw TreatyStatusRecords.Changed();
        return TreatyStatusRecords.Iso(parsed);
    }

    [GeneratedRegex(@"\A(?<number>[1-9][0-9]{0,2}): (?<title>.{1,300})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Title();

    [GeneratedRegex(@"\AEntry into force: (?<date>[0-9]{1,2}-[IVX]+-[0-9]{4})(?:\z|\s)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Entry();

    [GeneratedRegex(@"\ALast update: (?<date>[0-9]{1,2}-[IVX]+-[0-9]{4})(?:\z|\s)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Updated();

    [GeneratedRegex(@"\A\?csid=[0-9]{1,8}&disp=resdn\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NotificationQuery();

    [GeneratedRegex(@"\A\?mid=[0-9]{1,8}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AcceptanceQuery();
}
