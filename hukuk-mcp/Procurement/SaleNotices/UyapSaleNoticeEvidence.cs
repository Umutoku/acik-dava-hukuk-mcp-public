using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class UyapSaleNoticeEvidence
{
    private const string Republic = "t.c.";
    private const string NoticeHeading = "tasinmazin elektronik satis ortaminda acik artirma ilani";
    private const string DateAndTimeFormat = "dd/MM/yyyy HH:mm";
    private const int FirstPageTextLimit = 32 * 1024;
    private const int HeaderLineLimit = 16;

    internal static bool IsIssuer(string value) =>
        value is { Length: >= 8 and <= 160 } && !value.Any(char.IsControl) && IssuerPattern().IsMatch(Fold(value));

    internal static bool IsCaseNumber(string value) => CasePattern().IsMatch(value);

    internal static UyapSaleNoticeIdentity Read(byte[] bytes, string expectedIssuer, string expectedCase)
    {
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Changed();
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            return ReadFirstPage(ContentOrderTextExtractor.GetText(pdf.GetPage(1)), expectedIssuer, expectedCase);
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw Changed();
        }
    }

    internal static UyapSaleNoticeIdentity ReadFirstPage(string text, string expectedIssuer, string expectedCase)
    {
        if (text.Length is 0 or > FirstPageTextLimit)
            throw Changed();

        var lines = DocumentText.Clean(text).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var folded = lines.Select(Fold).ToArray();
        var header = folded.Take(HeaderLineLimit).ToArray();
        var form = Array.FindAll(header, line => FormPattern().IsMatch(line));
        var heading = Array.IndexOf(header, NoticeHeading);
        var republic = Array.IndexOf(header, Republic);
        if (form.Length != 1 || heading is < 3 or > HeaderLineLimit - 1 || republic < 0 || republic >= heading - 2 ||
            Array.IndexOf(header, form[0]) >= republic ||
            !header[heading - 1].Equals(expectedCase + " satis", StringComparison.Ordinal))
            throw Changed();

        var issuer = string.Join(' ', lines[(republic + 1)..(heading - 1)]);
        if (!IsIssuer(issuer) || !Fold(issuer).Equals(Fold(expectedIssuer), StringComparison.Ordinal))
            throw Changed();

        var schedule = folded[(heading + 1)..];
        var first = Array.IndexOf(schedule, "1.artirma");
        var second = Array.IndexOf(schedule, "2.artirma");
        if (first < 0 || second <= first || Array.FindLastIndex(schedule, line => line == "1.artirma") != first ||
            Array.FindLastIndex(schedule, line => line == "2.artirma") != second)
            throw Changed();

        var firstWindow = Window(1, schedule[(first + 1)..second]);
        var secondWindow = Window(2, schedule[(second + 1)..]);
        if (firstWindow.EndsAt >= secondWindow.StartsAt)
            throw Changed();

        return new(issuer, [firstWindow, secondWindow]);
    }

    private static UyapSaleAuctionWindow Window(int round, IEnumerable<string> lines)
    {
        var pattern = WindowLine();
        var matches = lines.Select(line => pattern.Match(line)).Where(match => match.Success).ToArray();
        if (matches is not [var start, var end] || start.Groups["label"].Value != "baslangic" || end.Groups["label"].Value != "bitis")
            throw Changed();
        var startsAt = DateFrom(start);
        var endsAt = DateFrom(end);
        if (startsAt >= endsAt)
            throw Changed();
        return new(round, startsAt, endsAt);
    }

    private static DateTime DateFrom(Match match) => DateTime.TryParseExact(
        match.Groups["date"].Value + " " + match.Groups["time"].Value, DateAndTimeFormat,
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : throw Changed();

    private static string Fold(string line)
    {
        var folded = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(line));
        return RoundPattern().Replace(folded, "$1.artirma");
    }

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.UyapSalePreviewIdentity));

    [GeneratedRegex(@"\A[0-9]{4}/[1-9][0-9]{0,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CasePattern();

    [GeneratedRegex(@"\A[a-z0-9 .()’'-]{4,145} (?:satis memurlugu|icra (?:ve iflas )?(?:mudurlugu|dairesi))\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IssuerPattern();

    [GeneratedRegex(@"\Aornek no\s*:\s*53\*?\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex FormPattern();

    [GeneratedRegex(@"\A([12])\s*\.?\s*artirma\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RoundPattern();

    [GeneratedRegex(@"\A(?<label>baslangic|bitis) tarih ve saati\s*:\s*(?<date>[0-9]{2}/[0-9]{2}/[0-9]{4})\s*-\s*(?<time>[0-9]{2}:[0-9]{2})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex WindowLine();
}

internal sealed record UyapSaleNoticeIdentity(string Issuer, UyapSaleAuctionWindow[] Windows);
internal sealed record UyapSaleAuctionWindow(int Round, DateTime StartsAt, DateTime EndsAt);
