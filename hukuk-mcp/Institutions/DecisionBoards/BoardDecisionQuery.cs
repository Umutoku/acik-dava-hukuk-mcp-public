using System.Globalization;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.BoardDecisionRoutes;
using static AcikDava.HukukMcp.BoardBroadcastDecisionIndex;

namespace AcikDava.HukukMcp;

internal sealed partial record BoardDecisionQuery(string Series, string Value, string? Meeting = null, string? Number = null,
    bool SearchBody = false)
{
    private const string All = "*";

    internal bool Browse => Value == All;

    internal bool Exact => Series switch
    {
        HskDiscipline => DisciplineKey().IsMatch(Value),
        HskEthics => EthicsArchiveKey().IsMatch(Value),
        EthicsViolation or EthicsPrinciple => BoardPublicEthicsIndex.IsNumber(Value),
        RtukDecision => Meeting is not null,
        RtukPrinciple => !Browse,
        _ => false
    };

    internal static BoardDecisionQuery? Parse(string source, string query)
    {
        var separator = query.IndexOf(':');
        var name = separator < 0 ? "" : SearchText.FoldTurkish(query[..separator].Trim());
        var value = (separator < 0 ? query : query[(separator + 1)..]).Trim();
        if (value != All && (value.Length is < 2 or > 100 || !value.Any(char.IsLetterOrDigit)))
            return null;
        var series = (source, name) switch
        {
            (Hsk, "" or "etik") => HskEthics,
            (Hsk, "disiplin") => HskDiscipline,
            (Ethics, "" or "ihlal") => EthicsViolation,
            (Ethics, "ilke") => EthicsPrinciple,
            (Rtuk, "" or "karar" or "metin") => RtukDecision,
            (Rtuk, "ilke") => RtukPrinciple,
            _ => null
        };
        if (series is null)
            return null;

        var candidate = series == RtukDecision && name != "metin" ? RtukKey().Match(value) : Match.Empty;
        if (series == HskDiscipline)
            value = RegulatorPublicationMarkup.Compact(value).Replace(' ', '-');
        return candidate.Success
            ? new(series, value, candidate.Groups["meeting"].Value, candidate.Groups["number"].Value)
            : new(series, value, SearchBody: name == "metin");
    }

    internal bool UsesPortalForm(SearchFilters filters) => Series == RtukDecision && (!Browse || HasDates(filters));

    internal HttpRequestMessage Request(Uri index, SearchFilters filters)
    {
        if (!UsesPortalForm(filters))
            return new(HttpMethod.Get, index);

        return new(HttpMethod.Post, index)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                [MeetingInput] = Meeting ?? "",
                [DecisionInput] = Number ?? "",
                [DecisionKindInput] = "1",
                [TitleInput] = !Browse && Meeting is null && !SearchBody ? Value : "",
                [TextInput] = !Browse && SearchBody ? Value : "",
                [FromInput] = AdjacentDay(filters.From, -1),
                [ToInput] = AdjacentDay(filters.To, 1)
            })
        };
    }

    internal bool Matches(BoardDecisionEntry entry)
    {
        if (Browse)
            return true;
        if (Series == RtukDecision)
            return Meeting is null || (entry.Meeting == Meeting && entry.Number == Number);
        if (Exact && Series != RtukPrinciple)
            return entry.Key.Equals(Value, StringComparison.OrdinalIgnoreCase);

        var term = SearchText.FoldTurkish(Series == HskDiscipline ? Value.Replace('-', ' ') : Value);
        return SearchText.FoldTurkish($"{entry.Title} {entry.Key} {entry.Keywords}").Contains(term, StringComparison.Ordinal);
    }

    internal static bool HasDates(SearchFilters filters) => filters.From is { Length: > 0 } || filters.To is { Length: > 0 };

    internal static bool MatchesDate(string value, SearchFilters filters)
    {
        if (!HasDates(filters))
            return true;
        return SearchRequest.TryDate(value, out var decisionDay) &&
            (!SearchRequest.TryDate(filters.From, out var first) || decisionDay >= first) &&
            (!SearchRequest.TryDate(filters.To, out var last) || decisionDay <= last);
    }

    private static string AdjacentDay(string? date, int days)
    {
        // The portal excludes records on an equal start/end day. Widen the form window and enforce inclusive dates locally.
        return SearchRequest.TryDate(date, out var day)
            ? day.AddDays(days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
    }

    [GeneratedRegex(@"\A(?<meeting>[0-9]{4}/[0-9]{1,4})/(?<number>[1-9][0-9]{0,3})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RtukKey();

    [GeneratedRegex(@"\A(?:[0-9]{2,3}|ceza-tayini)-(?:[a-z]|son)?-?[0-9]{0,2}\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DisciplineKey();

    [GeneratedRegex(@"\Akarar-[1-9][0-9]{0,2}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsArchiveKey();
}
