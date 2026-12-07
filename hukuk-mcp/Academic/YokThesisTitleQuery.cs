using System.Globalization;

namespace AcikDava.HukukMcp;

internal sealed record YokThesisTitleQuery(string Phrase, int? From, int? To, YokThesisOption? Type, YokThesisOption? Language)
{
    private const string Title = "baslik";
    private const string Year = "yil";
    private const string TypeLabel = "tur";
    private const string LanguageLabel = "dil";
    private static readonly StringComparer Turkish = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true);
    private static readonly YokThesisOption[] Types = [new("1", "Yüksek Lisans"), new("2", "Doktora")];
    private static readonly YokThesisOption[] Languages = [new("1", "Türkçe"), new("2", "İngilizce")];

    internal bool Advanced => From.HasValue || Type is not null || Language is not null;

    internal static YokThesisTitleQuery? Parse(string? query)
    {
        if (query is null || !SearchRequest.IsPublicQuery(query))
            return null;
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length > 4 || Field(parts[0]) is not (Title, var rawPhrase))
            return null;
        var words = rawPhrase.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var phrase = string.Join(' ', words);
        if (words.Length is < 2 or > 20 || phrase.Length is < 8 or > 100)
            return null;

        int? from = null;
        int? to = null;
        YokThesisOption? type = null;
        YokThesisOption? language = null;
        foreach (var part in parts.Skip(1))
        {
            switch (Field(part))
            {
                case (Year, var period) when from is null && TryPeriod(period, out var start, out var end):
                    from = start;
                    to = end;
                    break;
                case (TypeLabel, var thesisType) when type is null && Find(Types, thesisType) is { } selected:
                    type = selected;
                    break;
                case (LanguageLabel, var languageName) when language is null && Find(Languages, languageName) is { } selected:
                    language = selected;
                    break;
                default:
                    return null;
            }
        }
        return new(phrase, from, to, type, language);
    }

    internal bool Matches(int year, string thesisType, string language) =>
        (From is not { } from || To is { } to && year >= from && year <= to) &&
        (Type is null || Turkish.Equals(Type.Label, thesisType)) &&
        (Language is null || Turkish.Equals(Language.Label, language));

    private static (string Key, string Value) Field(string part) =>
        part.Split(':', 2, StringSplitOptions.TrimEntries) is [var label, var value]
            ? (SearchText.FoldTurkish(label), value) : ("", "");

    private static YokThesisOption? Find(YokThesisOption[] options, string value) =>
        options.SingleOrDefault(item => Turkish.Equals(item.Label, value));

    private static bool TryPeriod(string value, out int from, out int to)
    {
        from = to = 0;
        var range = value.Split('-', 2, StringSplitOptions.TrimEntries);
        if (!TryYear(range[0], out from))
            return false;
        if (range.Length == 1)
        {
            to = from;
            return true;
        }
        return TryYear(range[1], out to) && from <= to;
    }

    private static bool TryYear(string value, out int year) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out year) &&
        value.Length == 4 && year is >= 1900 and <= 2200;
}

internal sealed record YokThesisOption(string Code, string Label);
