using System.Security.Cryptography;
using System.Globalization;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class YokThesisMarkup
{
    private const string ResultTitle = "Ulusal Tez Merkezi | Arama Sonuçları";
    private const string NoResults = "Sonuç bulunamadı";
    private const string ResultCountStart = "Arama sonucunda ";
    private const string ResultCountEnd = " kayıt bulundu.";
    private const string ReferenceStart = "const referenceData =";
    private const string NumberLabel = "Tez No:";
    private const int MaximumCards = 50;
    private const int TitleLimit = 10;
    private const string NumberProof = "official-yok-thesis-number-search";
    private const string TitleProof = "official-yok-thesis-title-search";
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    internal static void ValidateHome(byte[] bytes, string field)
    {
        using var html = Parse(bytes);
        var forms = html.QuerySelectorAll("form").Where(form =>
            form.GetAttribute("action") == YokThesisSearchClient.FormAction &&
            string.Equals(form.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (forms is not [var candidate] || candidate.QuerySelector("input[name=neden]") is null ||
            candidate.QuerySelector($"input.nevi-checkbox[value='{field}']") is null)
            throw Changed();
    }

    internal static bool RequiresVerification(byte[] bytes)
    {
        using var html = Parse(bytes);
        return html.QuerySelector("form#challenge-form, [data-sitekey], iframe[src*='captcha'], script[src*='challenge-platform']") is not null;
    }

    internal static SearchPage Read(byte[] bytes, string number, DateTimeOffset now)
    {
        using var html = Parse(bytes);
        var (cards, total) = ReadCards(html);
        if (cards.Length == 0)
            return new([], 0, 1, SearchScope: YokThesisSearchClient.Scope, HasMore: false);
        if (total != 1 || cards is not [{ Number: var actual } match] || actual != number)
            throw Changed();
        using var reference = ReadReferences(html);
        var document = ReadRecord(match, reference.RootElement, NumberProof, now);
        return new([document], 1, 1, SearchScope: YokThesisSearchClient.Scope, HasMore: false);
    }

    internal static SearchPage ReadTitle(byte[] bytes, YokThesisTitleQuery input, DateTimeOffset now)
    {
        using var html = Parse(bytes);
        var (cards, total) = ReadCards(html);
        var scope = input.Advanced ? YokThesisSearchClient.DetailedTitleScope : YokThesisSearchClient.TitleScope;
        if (cards.Length == 0)
            return new([], 0, TitleLimit, SearchScope: scope, HasMore: false);
        using var reference = ReadReferences(html);
        var selected = cards.Where(card => Turkish.IndexOf(card.Title, input.Phrase, CompareOptions.IgnoreCase) >= 0).ToArray();
        var records = selected.Take(TitleLimit).Select(card => ReadRecord(card, reference.RootElement, TitleProof, now, input)).ToArray();
        var partial = total != cards.Length || selected.Length > TitleLimit;
        return new(records, selected.Length, TitleLimit, SearchScope: scope, HasMore: false,
            TotalKnown: !partial, IncompleteReason: partial ? ResearchMessages.Get(ResearchMessages.YokThesisTitleLimit) : null);
    }

    private static (Card[] Cards, int Total) ReadCards(IDocument html)
    {
        if (Normalize(html.QuerySelector("title")?.TextContent) != ResultTitle)
            throw Changed();
        var body = html.QuerySelector("#results-body");
        if (body is null)
        {
            var warnings = html.QuerySelectorAll(".empty-result .warning-text p").Take(2).ToArray();
            return warnings is [var warning] && Normalize(warning.TextContent) == NoResults &&
                html.QuerySelector(".result-card, .result-count-text") is null ? ([], 0) : throw Changed();
        }
        var htmlCards = body.QuerySelectorAll(".result-card").Take(MaximumCards + 1).ToArray();
        var total = ReadTotal(html);
        if (htmlCards.Length is 0 or > MaximumCards || total < htmlCards.Length)
            throw Changed();

        var cards = htmlCards.Select(CardOf).ToArray();
        if (cards.DistinctBy(card => card.Index, StringComparer.Ordinal).Count() != cards.Length ||
            cards.DistinctBy(card => card.Number, StringComparer.Ordinal).Count() != cards.Length)
            throw Changed();
        return (cards, total);
    }

    private static int ReadTotal(IDocument html)
    {
        var counts = html.QuerySelectorAll(".result-count-text").Take(2).ToArray();
        if (counts is not [var count] || Normalize(count.TextContent) is not { } text ||
            !text.StartsWith(ResultCountStart, StringComparison.Ordinal) || !text.EndsWith(ResultCountEnd, StringComparison.Ordinal) ||
            text.Length <= ResultCountStart.Length + ResultCountEnd.Length ||
            !int.TryParse(text.AsSpan(ResultCountStart.Length, text.Length - ResultCountStart.Length - ResultCountEnd.Length),
                NumberStyles.None, CultureInfo.InvariantCulture, out var total))
            throw Changed();
        return total;
    }

    private static Card CardOf(IElement card)
    {
        var index = card.GetAttribute("data-index");
        var title = Normalize(card.QuerySelector(".card-title")?.TextContent);
        var number = ReadNumber(card);
        if (string.IsNullOrEmpty(title) || title.Length > 1000 || !YokThesisSearchClient.IsThesisNumber(number) ||
            index is null || !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var position) ||
            position < 0 || position >= MaximumCards)
            throw Changed();
        return new(index, number!, title);
    }

    private static SearchDocument ReadRecord(Card card, JsonElement references, string proof, DateTimeOffset now,
        YokThesisTitleQuery? query = null)
    {
        var (index, number, title) = card;
        var meta = ObjectField(ObjectField(references, index), "meta");
        if (ReadField(meta, "title", 1000) != title)
            throw Changed();

        var year = ReadField(meta, "year", 4);
        if (year.Length != 4 || !int.TryParse(year, NumberStyles.None, CultureInfo.InvariantCulture, out var published))
            throw Changed();
        var university = ReadField(meta, "yer", 200).Split(" /", 2, StringSplitOptions.TrimEntries)[0];
        var thesisType = ReadField(meta, "type", 80);
        var language = ReadField(meta, "lang", 80);
        if (university.Length == 0 || query?.Matches(published, thesisType, language) == false)
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = proof,
            ["thesisNo"] = number,
            ["publicationYear"] = year,
            ["university"] = university,
            ["documentType"] = thesisType,
            ["language"] = language,
            ["publicationStatus"] = "metadata-only",
            ["digestScope"] = "selected-metadata"
        };
        var digest = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { number, title, year, university, thesisType, language }));
        return new SearchDocument($"{YokThesisSearchClient.Source}:{number}", YokThesisSearchClient.Source, title,
            YokThesisSearchClient.Home.AbsoluteUri, "", "", number, "", now, Convert.ToHexStringLower(digest))
        {
            Details = details
        };
    }

    private static string? ReadNumber(IElement card)
    {
        var labels = card.QuerySelectorAll(".card-info > strong").Where(label => Normalize(label.TextContent) == NumberLabel).ToArray();
        return labels is [var label] && label.ParentElement is { } parent && Normalize(parent.TextContent) is { } text &&
            text.StartsWith(NumberLabel, StringComparison.Ordinal) ? text[NumberLabel.Length..].Trim() : null;
    }

    private static JsonDocument ReadReferences(IDocument html)
    {
        var declarations = html.QuerySelectorAll("script").Select(script => script.TextContent.TrimStart())
            .Where(script => script.StartsWith(ReferenceStart, StringComparison.Ordinal)).Take(2).ToArray();
        if (declarations is not [var declaration])
            throw Changed();
        try
        {
            var json = Encoding.UTF8.GetBytes(declaration[ReferenceStart.Length..]);
            var reader = new Utf8JsonReader(json, new JsonReaderOptions { AllowTrailingCommas = true, MaxDepth = 8 });
            return JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static string ReadField(JsonElement meta, string name, int limit)
    {
        var values = meta.EnumerateObject().Where(item => item.NameEquals(name)).Take(2).ToArray();
        if (values is not [var value] || value.Value.ValueKind != JsonValueKind.String ||
            Normalize(value.Value.GetString()) is not { } text || text.Length is 0 || text.Length > limit || text.Any(char.IsControl))
            throw Changed();
        return text;
    }

    private static JsonElement ObjectField(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object)
            throw Changed();
        var values = parent.EnumerateObject().Where(item => item.NameEquals(name)).Take(2).ToArray();
        return values is [var property] && property.Value.ValueKind == JsonValueKind.Object ? property.Value : throw Changed();
    }

    private static IDocument Parse(byte[] bytes) => new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
    private static string? Normalize(string? value) => value is null ? null : string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.YokThesisResponse));

    private sealed record Card(string Index, string Number, string Title);
}
