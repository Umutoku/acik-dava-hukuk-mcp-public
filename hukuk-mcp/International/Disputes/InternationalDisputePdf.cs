using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using static AcikDava.HukukMcp.InternationalDisputeSearchClient;

namespace AcikDava.HukukMcp;

internal static partial class InternationalDisputePdf
{
    internal const string WtoScope = "wto-article-25-award";
    internal const string WipoScope = "wipo-udrp-panel-decision";
    private const string WipoPublisher = "WIPO Arbitration and Mediation Center";
    private const int MaximumPages = 300;

    internal static SearchPage Wto(Lookup lookup, byte[] bytes, DateTimeOffset retrievedAt, CancellationToken cancellation)
    {
        var (first, _, pages) = ReadCitationPages(bytes, includeLast: false, cancellation);
        var date = ReadWto(lookup.Number, first);
        var symbol = $"WT/{lookup.Number}/ARB25";
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = WtoScope,
            ["proof"] = "official-wto-award-pdf",
            ["caseNumber"] = lookup.Number,
            ["documentSymbol"] = symbol,
            ["termsUrl"] = "https://www.wto.org/english/info_e/copyrights_permissions_e.htm"
        };
        return Single(lookup, WtoSource, $"{symbol} · Award of the Arbitrators", InternationalDisputeHtml.WtoPublisher,
            lookup.Number, symbol, date, bytes, pages, details, WtoScope, retrievedAt);
    }

    internal static SearchPage Wipo(Lookup lookup, byte[] bytes, DateTimeOffset retrievedAt, CancellationToken cancellation)
    {
        var (first, last, pages) = ReadCitationPages(bytes, includeLast: true, cancellation);
        var date = ReadWipo(lookup.Number, first, last);
        var details = new Dictionary<string, string>
        {
            ["documentKind"] = WipoScope,
            ["proof"] = "official-wipo-udrp-pdf",
            ["caseNumber"] = lookup.Number,
            ["termsUrl"] = "https://www.wipo.int/en/web/terms-of-use"
        };
        return Single(lookup, WipoSource, $"WIPO {lookup.Number} · Administrative Panel Decision", WipoPublisher,
            "", lookup.Number, date, bytes, pages, details, WipoScope, retrievedAt);
    }

    internal static string ReadWto(string number, string first)
    {
        var match = WtoHeader().Match(Compact(first));
        if (!match.Success || match.Groups["case"].Value != number ||
            !InternationalDisputeHtml.TryEnglishDate(match.Groups["date"].Value, out var date) ||
            !Compact(first).Contains("AWARD OF THE ARBITRATORS", StringComparison.OrdinalIgnoreCase))
            throw Changed();
        return date;
    }

    internal static string ReadWipo(string number, string first, string last)
    {
        var header = Compact(first);
        var match = WipoHeader().Match(header);
        var dates = WipoDate().Matches(Compact(last));
        if (!header.Contains("ADMINISTRATIVE PANEL DECISION", StringComparison.OrdinalIgnoreCase) ||
            !match.Success || !match.Groups["case"].Value.Equals(number, StringComparison.OrdinalIgnoreCase) ||
            dates.Count != 1 || !InternationalDisputeHtml.TryEnglishDate(dates[0].Groups["date"].Value, out var date))
            throw Changed();
        return date;
    }

    private static SearchPage Single(Lookup lookup, string source, string title, string court, string basis, string number, string date,
        byte[] bytes, int pages, Dictionary<string, string> details, string scope, DateTimeOffset retrievedAt)
    {
        details["pageCount"] = pages.ToString(System.Globalization.CultureInfo.InvariantCulture);
        details["documentUrl"] = lookup.Url.AbsoluteUri;
        var document = new SearchDocument($"{source}:{number}", source, title, lookup.Url.AbsoluteUri, court,
            basis, number, date, retrievedAt, Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
        return new([document], 1, 1, SearchScope: scope, HasMore: false);
    }

    private static (string First, string Last, int Pages) ReadCitationPages(byte[] bytes, bool includeLast, CancellationToken cancellation)
    {
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (!bytes.AsSpan().StartsWith("%PDF-"u8)) throw Changed();
            using var pdf = PdfDocument.Open(bytes);
            if (pdf.NumberOfPages is <= 0 or > MaximumPages) throw Changed();
            var first = ReadPage(pdf, 1, cancellation);
            var last = !includeLast ? "" : pdf.NumberOfPages == 1 ? first : ReadPage(pdf, pdf.NumberOfPages, cancellation);
            return (first, last, pdf.NumberOfPages);
        }
        catch (Exception error) when (error is not (ResearchFailure or OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    private static string ReadPage(PdfDocument document, int page, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var text = ContentOrderTextExtractor.GetText(document.GetPage(page));
        return text.Length <= 24000 ? text : throw Changed();
    }

    private static string Compact(string text) => RegulatorPublicationMarkup.Compact(text);

    [GeneratedRegex(@"\bWT/(?<case>DS[1-9][0-9]{0,3})/ARB25\s+(?<date>[0-9]{1,2} [A-Za-z]+ [0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex WtoHeader();

    [GeneratedRegex(@"\bCase No\.\s+(?<case>D20[0-9]{2}-[0-9]{4,5})\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex WipoHeader();

    [GeneratedRegex(@"\bDate:\s+(?<date>[A-Za-z]+ [0-9]{1,2}, [0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex WipoDate();
}
