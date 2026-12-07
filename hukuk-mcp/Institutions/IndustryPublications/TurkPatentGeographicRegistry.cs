using AngleSharp.Dom;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class TurkPatentGeographicRegistry
{
    internal static IndustryPublicationRow Read(byte[] bytes, Uri address, string recordId)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var main = html.QuerySelector("main") ?? throw IndustryPublicationSearchClient.Changed();
        var fields = ReadFields(main);
        var title = Compact(main.QuerySelector("h1")?.TextContent);
        var filing = fields.GetValueOrDefault("dosya numarasi", "");
        var number = fields.GetValueOrDefault("tescil numarasi", "");
        var status = fields.GetValueOrDefault("durum", "");
        if (title is not { Length: >= 3 and <= 250 } || !FileNumber().IsMatch(filing) ||
            !IndustryPublicationQuery.IsNumber(number) || number.Contains('/') || SearchText.FoldTurkish(status) != "tescilli" ||
            !IndustryPublicationDate.TryRead(fields.GetValueOrDefault("tescil tarihi", ""), out var date))
            throw IndustryPublicationSearchClient.Unverified();
        return new("sicil", number, date, title, address)
        {
            RecordId = recordId,
            ApplicationNumber = filing,
            Status = status
        };
    }

    private static Dictionary<string, string> ReadFields(IElement main)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var term in main.QuerySelectorAll("dl dt"))
        {
            var key = SearchText.FoldTurkish(Compact(term.TextContent));
            if (key is not ("dosya numarasi" or "tescil numarasi" or "tescil tarihi" or "durum"))
                continue;
            if (term.NextElementSibling is not { LocalName: "dd" } value || !fields.TryAdd(key, Compact(value.TextContent)))
                throw IndustryPublicationSearchClient.Changed();
        }
        return fields;
    }

    private static string Compact(string? text) => RegulatorPublicationMarkup.Compact(text ?? "");

    [GeneratedRegex(@"\A[CGR][12][0-9]{3}/[0-9]{2,8}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex FileNumber();
}
