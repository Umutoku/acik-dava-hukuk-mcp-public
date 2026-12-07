using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class OhchrJurisRecords
{
    private const string RecordPath = "/casedetails/";
    private const string EnglishPath = "/en-US";
    private const string SymbolSelector = "p.un-style-detail-symbol";
    private const string LabelSelector = "p.un-style-detail-label";
    private static readonly Uri Origin = new($"https://{OfficialBudgetHosts.OhchrJuris}");

    internal sealed record Locator(string RecordId, string? ExpectedSymbol)
    {
        internal Uri Address => new(Origin, RecordPath + RecordId + EnglishPath);

        internal static Locator Parse(string query)
        {
            var parts = query.Split('|', StringSplitOptions.TrimEntries);
            var input = parts[0];
            var prefix = Origin.GetLeftPart(UriPartial.Authority) + RecordPath;
            if (input.Length > prefix.Length + EnglishPath.Length && input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                input.EndsWith(EnglishPath, StringComparison.OrdinalIgnoreCase))
                input = input[prefix.Length..^EnglishPath.Length];
            var expected = parts.Length == 2 ? parts[1].ToUpperInvariant() : null;
            if (!RecordIdPattern().IsMatch(input) || parts.Length > 2 ||
                (expected is not null && !DocumentSymbol().IsMatch(expected)))
                throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.OhchrJurisQuery));
            return new(input, expected);
        }
    }

    internal static SearchDocument Read(byte[] bytes, Locator locator, DateTimeOffset retrievedAt)
    {
        using var page = RegulatorPublicationMarkup.Parse(bytes);
        var symbols = page.QuerySelectorAll(SymbolSelector);
        if (symbols.Length != 1)
            throw Changed();
        var symbol = Compact(symbols[0].TextContent).ToUpperInvariant();
        var parts = DocumentSymbol().Match(symbol);
        if (!parts.Success || (locator.ExpectedSymbol is { } expected && symbol != expected))
            throw Changed();

        var labels = page.QuerySelectorAll(LabelSelector);
        var communications = ReadCommunications(Value(Label(labels, "Communication number(s):")), parts);
        var session = Value(Label(labels, "Session No"));
        if (session != parts.Groups["session"].Value)
            throw Changed();
        var decisionType = Value(Label(labels, "Type of decision:"));
        var day = Value(Label(labels, "Date of decision"));
        if (!DecisionType().IsMatch(decisionType) ||
            !DateOnly.TryParseExact(day, "d MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw Changed();

        var countryLabel = Label(labels, "Country");
        var country = Value(countryLabel);
        if (country.Length > 192 || !CountryName().IsMatch(country))
            throw Changed();
        var committee = parts.Groups["committee"].Value is "E/C.12" ? "CESCR" : parts.Groups["committee"].Value;
        var details = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["documentKind"] = "un-treaty-body-decision",
            ["proof"] = "official-ohchr-jurisprudence-record",
            ["committee"] = committee,
            ["documentSymbol"] = symbol,
            ["communicationNumber"] = communications,
            ["decisionType"] = decisionType,
            ["country"] = country,
            ["sessionNumber"] = session,
            ["scopeNote"] = ResearchMessages.Get(ResearchMessages.OhchrJurisScope)
        };
        // Some multi-country records show only the first country's flag.
        if (!country.Contains(',') && countryLabel.QuerySelector("img[src]") is { } flag &&
            flag.GetAttribute("alt") is { } name && Compact(name) == country &&
            FlagPath().Match(flag.GetAttribute("src")!) is { Success: true } match)
            details["countryCode"] = match.Groups["country"].Value;

        // Limit the record to public citation facts. Titles and author fields may identify complainants.
        return new($"{OhchrJurisSearchClient.Source}:{locator.RecordId}", OhchrJurisSearchClient.Source,
            symbol, locator.Address.AbsoluteUri, committee, symbol, communications,
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), retrievedAt)
        { Details = details };
    }

    private static string ReadCommunications(string raw, Match symbol)
    {
        var numbers = raw.Split(',', StringSplitOptions.TrimEntries);
        var year = symbol.Groups["year"].Value;
        var start = Number(symbol.Groups["first"].Value);
        var end = symbol.Groups["last"].Success ? Number(symbol.Groups["last"].Value) : start;
        if (end < start || numbers.Length != end - start + 1)
            throw Changed();
        var confirmed = new HashSet<int>();
        foreach (var number in numbers)
        {
            var pair = CommunicationNumber().Match(number);
            if (!pair.Success || pair.Groups["year"].Value != year)
                throw Changed();
            var item = Number(pair.Groups["number"].Value);
            if (item < start || item > end || !confirmed.Add(item))
                throw Changed();
        }
        return string.Join(", ", numbers);
    }

    private static int Number(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    private static IElement Label(IEnumerable<IElement> elements, string text)
    {
        var matches = elements.Where(item => Compact(item.TextContent) == text).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : throw Changed();
    }

    private static string Value(IElement label) => label.NextElementSibling is { LocalName: "p" } field
        ? Compact(field.TextContent) : throw Changed();

    private static string Compact(string value) => RegulatorPublicationMarkup.Compact(value);

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.OhchrJurisResponse));

    [GeneratedRegex(@"\A[1-9][0-9]{0,8}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RecordIdPattern();

    [GeneratedRegex(@"\A(?<committee>CCPR|CAT|CEDAW|CERD|CED|CRC|CRPD|E/C\.12)/C/(?<session>[1-9][0-9]{0,3})/D/(?<first>[0-9]{1,7})(?:-(?<last>[0-9]{1,7}))?/(?<year>[12][0-9]{3})(?:/(?:REV|CORR|ADD)\.[1-9][0-9]?)?\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocumentSymbol();

    [GeneratedRegex(@"\A(?<number>[0-9]{1,7})/(?<year>[12][0-9]{3})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CommunicationNumber();

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z -]{2,59}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionType();

    [GeneratedRegex(@"\A\p{L}[\p{L}\p{M} .,'’()&-]+\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CountryName();

    [GeneratedRegex(@"\A/?assets/img/flags/(?<country>[A-Z]{3})\.gif\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex FlagPath();
}
