using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class TurkPatentBulletinCover
{
    internal const string TrademarkSeries = "marka";
    internal const string DesignSeries = "tasarim";
    private const string Publisher = "turk patent ve marka kurumu";
    private const string FormerPublisher = "turk patent enstitusu";
    private const string ContentsTitle = "icindekiler";
    private const string DesignContentsEntry = "tasarim bulteni sirali listesi";
    private const string TrademarkCodesTitle = "resmi marka bulteninde yayinlanan uluslararasi kodlar ve aciklamalari";
    private const string TrademarkAnnotationsEntry = "marka bulteni serhleri";
    private const string OfficialNoticeEntry = "baskanligindan ilan olunmustur";
    private const int ContentsPage = 3;
    private const int TrademarkCodesPage = 7;
    private const int MaxEvidenceCharacters = 12_000;

    internal static void Verify(Stream input, string series, string issue, DateOnly publicationDate)
    {
        try
        {
            Span<byte> signature = stackalloc byte[5];
            input.ReadExactly(signature);
            if (!signature.SequenceEqual("%PDF-"u8))
                throw IndustryPublicationSearchClient.Unverified();
            input.Position = 0;
            using var pdf = PdfDocument.Open(input);
            var cover = ReadPage(pdf, 1);
            if (!MatchesCoverIdentity(cover, issue, publicationDate) ||
                !(HasPublisher(cover, publicationDate) && HasSeries(cover, series) ||
                  HasIllustratedCoverEvidence(pdf, cover, series, issue, publicationDate)))
                throw IndustryPublicationSearchClient.Unverified();
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw IndustryPublicationSearchClient.Unverified();
        }
    }

    private static bool MatchesCoverIdentity(string cover, string issue, DateOnly publicationDate)
    {
        var numbers = Issues().Matches(cover).Select(match => match.Groups["number"].Value)
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        var dates = Dates().Matches(cover).Select(match => match.Groups["date"].Value)
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return numbers is [var number] && number == issue && dates is [var date] &&
            IndustryPublicationDate.TryRead(date, out var printedDate) && printedDate == publicationDate;
    }

    private static bool HasPublisher(string cover, DateOnly date) =>
        cover.Contains(Publisher, StringComparison.Ordinal) ||
        date < IndustryPublicationSeries.PatentInstitutionRename && cover.Contains(FormerPublisher, StringComparison.Ordinal);

    private static bool HasSeries(string cover, string series) => series switch
    {
        TrademarkSeries => TrademarkTitle().IsMatch(cover) && !DesignTitle().IsMatch(cover),
        DesignSeries => DesignTitle().IsMatch(cover) && !TrademarkTitle().IsMatch(cover),
        _ => false
    };

    private static bool HasIllustratedCoverEvidence(PdfDocument pdf, string cover, string series, string issue,
        DateOnly publicationDate)
    {
        if (pdf.NumberOfPages < ContentsPage)
            return false;
        var contents = ReadPage(pdf, ContentsPage);
        if (!contents.StartsWith(ContentsTitle, StringComparison.Ordinal))
            return false;

        return series switch
        {
            DesignSeries => !TrademarkTitle().IsMatch(cover) &&
                contents.Contains(DesignContentsEntry, StringComparison.Ordinal) &&
                contents.Contains(Publisher + " " + OfficialNoticeEntry, StringComparison.Ordinal),
            TrademarkSeries => !DesignTitle().IsMatch(cover) &&
                contents.Contains(TrademarkCodesTitle, StringComparison.Ordinal) &&
                contents.Contains(TrademarkAnnotationsEntry, StringComparison.Ordinal) &&
                pdf.NumberOfPages >= TrademarkCodesPage &&
                MatchesTrademarkCodesPage(ReadPage(pdf, TrademarkCodesPage), issue, publicationDate),
            _ => false
        };
    }

    private static bool MatchesTrademarkCodesPage(string page, string issue, DateOnly publicationDate)
    {
        if (!page.StartsWith(TrademarkCodesTitle, StringComparison.Ordinal))
            return false;
        var footer = TrademarkFooter().Match(page);
        return footer.Success && footer.Groups["number"].Value == issue &&
            footer.Groups["year"].Value == publicationDate.ToString("yyyy", CultureInfo.InvariantCulture) &&
            IndustryPublicationDate.TryRead(footer.Groups["date"].Value, out var date) && date == publicationDate;
    }

    private static string ReadPage(PdfDocument pdf, int number)
    {
        var text = ContentOrderTextExtractor.GetText(pdf.GetPage(number));
        return SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text[..Math.Min(MaxEvidenceCharacters, text.Length)]));
    }

    [GeneratedRegex(@"\bmarka\s+bulteni\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TrademarkTitle();

    [GeneratedRegex(@"\btasarim(?:lar)?\s+bulteni\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DesignTitle();

    [GeneratedRegex(@"\bsayi\s*:?\s*(?<number>[1-9][0-9]{0,6})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Issues();

    [GeneratedRegex(@"\b(?:yayim|yayin)\s+tarihi\s*:?\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Dates();

    [GeneratedRegex(@"(?:^|[^0-9])(?<year>[12][0-9]{3})/(?<number>[1-9][0-9]{0,6})\s+resmi\s+marka\s+bulteni\s+" +
        Publisher + @"\s+yayin\s+tarihi\s*:?\s*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+7\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TrademarkFooter();
}
