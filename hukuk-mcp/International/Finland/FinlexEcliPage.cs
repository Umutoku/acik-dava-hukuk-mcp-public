using System.Globalization;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed record FinlexEcliEvidence(string DecisionDate, string? LedgerNumber);

internal static class FinlexEcliPage
{
    private const string EmbeddedData = "self.__next_f.push(";
    private const string DefinitionList = "[\"$\",\"dl\",";
    private const string EcliTerm = "ECLI-tunnus";
    private const string DateTerm = "Antopäivä";
    private const string YearTerm = "Tapausvuosi";
    private const string LedgerTerm = "Taltio";
    private const string IsoDateFormat = "yyyy-MM-dd";
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly JsonDocumentOptions JsonLimits = new() { MaxDepth = 48 };

    internal static FinlexEcliEvidence Read(byte[] bytes, string expectedUrl, string ecli, string citation, int year)
    {
        try
        {
            using var html = new HtmlParser().ParseDocument(Utf8.GetString(bytes));
            var canonical = html.Head?.QuerySelectorAll("link[rel='canonical']");
            if (canonical is not [var declared] || declared.GetAttribute("href") != expectedUrl ||
                html.Title?.StartsWith(citation + " | ", StringComparison.Ordinal) != true)
                throw Changed();

            // The public HTML currently renders these definition lists from embedded JSON.
            // Read that payload as inert data, without running scripts or requesting other endpoints.
            var states = ReadStates(html);
            FinlexEcliEvidence? supporting = null;
            foreach (var line in states.Split('\n'))
            {
                var separator = line.IndexOf(':');
                if (separator is < 1 or > 12 || line.AsSpan(0, separator).IndexOfAnyExcept("0123456789abcdefABCDEF") >= 0)
                    continue;

                var value = line.AsSpan(separator + 1);
                if (!value.StartsWith(DefinitionList, StringComparison.Ordinal) || !value.Contains(EcliTerm, StringComparison.Ordinal))
                    continue;

                using var row = JsonDocument.Parse(value.ToString(), JsonLimits);
                var metadata = ReadMetadata(row.RootElement, ecli, year);
                if (supporting is not null && supporting != metadata)
                    throw Changed();
                supporting = metadata;
            }

            return supporting ?? throw Changed();
        }
        catch (Exception error) when (error is JsonException or DecoderFallbackException)
        {
            throw Changed();
        }
    }

    private static string ReadStates(IDocument html)
    {
        var data = new StringBuilder();
        foreach (var script in html.QuerySelectorAll("script:not([src])"))
        {
            var text = script.TextContent.AsSpan().Trim().TrimEnd(';');
            if (!text.StartsWith(EmbeddedData, StringComparison.Ordinal) || text[^1] != ')')
                continue;

            using var chunk = JsonDocument.Parse(text[EmbeddedData.Length..^1].ToString(), JsonLimits);
            if (chunk.RootElement is { ValueKind: JsonValueKind.Array } node && node.GetArrayLength() == 2 &&
                node[0].ValueKind == JsonValueKind.Number && node[0].TryGetInt32(out var channel) && channel == 1 &&
                node[1].ValueKind == JsonValueKind.String)
                data.Append(node[1].GetString());
        }

        return data.ToString();
    }

    private static FinlexEcliEvidence ReadMetadata(JsonElement list, string ecli, int year)
    {
        var entries = Children(Props(list, "dl"));
        var displayedYear = GetTerm(entries, YearTerm);
        if (displayedYear.ValueKind != JsonValueKind.Number || !displayedYear.TryGetInt32(out var actualYear) || actualYear != year)
            throw Changed();

        var ecliChildren = Children(Props(GetTerm(entries, EcliTerm), "div"));
        if (ecliChildren.ValueKind != JsonValueKind.Array || ecliChildren.GetArrayLength() < 1 ||
            Text(Children(Props(ecliChildren[0], "span"))) != ecli)
            throw Changed();

        var dateChildren = GetTerm(entries, DateTerm);
        if (dateChildren.ValueKind != JsonValueKind.Array || dateChildren.GetArrayLength() < 1 ||
            !Props(dateChildren[0], "time").TryGetProperty("dateTime", out var date) ||
            Text(date) is not { } iso ||
            !DateOnly.TryParseExact(iso, IsoDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) || published.Year != year)
            throw Changed();

        var ledger = Text(GetTerm(entries, LedgerTerm, optional: true));
        return new(iso, ledger is { Length: > 0 and <= 8 } && ledger.All(char.IsAsciiDigit) ? ledger : null);
    }

    private static JsonElement GetTerm(JsonElement entries, string label, bool optional = false)
    {
        if (entries.ValueKind != JsonValueKind.Array)
            throw Changed();

        JsonElement found = default;
        foreach (var item in entries.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 4 || Text(item[2]) != label)
                continue;

            var pair = Children(Props(item));
            if (found.ValueKind != JsonValueKind.Undefined || pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2 ||
                Text(Children(Props(pair[0], "dt"))) != label)
                throw Changed();
            found = Children(Props(pair[1], "dd"));
        }

        return optional || found.ValueKind != JsonValueKind.Undefined ? found : throw Changed();
    }

    private static JsonElement Props(JsonElement node, string? tag = null) =>
        node.ValueKind == JsonValueKind.Array && node.GetArrayLength() == 4 && Text(node[0]) == "$" &&
        (tag is null || Text(node[1]) == tag) && node[3].ValueKind == JsonValueKind.Object ? node[3] : throw Changed();

    private static JsonElement Children(JsonElement props) => props.TryGetProperty("children", out var child) ? child : throw Changed();

    private static string? Text(JsonElement element) => element.ValueKind == JsonValueKind.String ? element.GetString() : null;

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliFiResponse));
}
