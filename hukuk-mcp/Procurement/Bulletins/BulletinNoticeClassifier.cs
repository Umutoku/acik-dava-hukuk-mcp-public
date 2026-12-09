using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class BulletinNoticeClassifier
{
    internal const string Preliminary = "on-ilan";
    internal const string Initial = "ilk-ilan";
    internal const string Correction = "duzeltme";
    internal const string Cancellation = "iptal";
    internal const string Outcome = "sonuc";
    internal const string Unverified = "dogrulanamadi";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static Evidence Read(PdfDocument pdf, string ikn, bool resultFile, int pageLimit, CancellationToken token)
    {
        var matches = new Dictionary<string, int>(StringComparer.Ordinal);
        var referencePattern = new Regex(@"(?<![0-9])" + Regex.Escape(ikn).Replace("/", @"\s*/\s*", StringComparison.Ordinal) +
            @"(?![0-9])", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        int? referencePage = null;
        int? bodyPage = null;
        foreach (var notice in ReadBodies(pdf, resultFile, pageLimit, token, (page, text) =>
        {
            if (referencePage is null && referencePattern.IsMatch(text))
                referencePage = page;
        }))
        {
            if (notice.Ikn != ikn)
                continue;
            bodyPage ??= notice.Page;
            if (notice.Type is { } type)
                matches.TryAdd(type, notice.Page);
        }
        if (matches.Count == 0 && (bodyPage ?? referencePage) is { } unverifiedPage)
            matches.Add(Unverified, unverifiedPage);
        return new(matches, referencePage);
    }

    internal static IEnumerable<Body> ReadBodies(PdfDocument pdf, bool resultFile, int pageLimit, CancellationToken token,
        Action<int, string>? observePage = null, Action<int, int>? observeBoundary = null)
    {
        string? section = resultFile ? Outcome : null;
        string? heading = null;
        foreach (var page in pdf.GetPages().Take(pageLimit))
        {
            token.ThrowIfCancellationRequested();
            var text = ContentOrderTextExtractor.GetText(page);
            observePage?.Invoke(page.Number, text);
            var nextOffset = 0;
            foreach (var value in text.Split('\n'))
            {
                var offset = nextOffset;
                nextOffset += value.Length + 1;
                var line = value.Trim();
                if (line.Length is 0 or > 140)
                    continue;

                var folded = Spaces().Replace(SearchText.FoldTurkish(line), " ");
                var chapter = SectionHeading().Match(folded);
                if (chapter.Success && line == line.ToUpper(Turkish))
                {
                    observeBoundary?.Invoke(page.Number, offset);
                    section = Type(chapter.Groups[1].Value);
                    heading = null;
                    continue;
                }

                if (line == line.ToUpper(Turkish) && Type(folded) is { } explicitType)
                {
                    observeBoundary?.Invoke(page.Number, offset);
                    heading = explicitType;
                    continue;
                }

                var match = BodyIdentifier().Match(folded);
                if (!match.Success)
                    continue;
                yield return new(match.Groups[1].Value + "/" + match.Groups[2].Value, heading ?? section, page.Number, offset);
                heading = null;
            }
        }
    }

    private static string? Type(string label) => label switch
    {
        "ihale on ilani" or "ihale on ilanlari" or "on ilan" or "on ilanlari" => Preliminary,
        "ihale ilani" or "ihale ilanlari" or "cerceve anlasma ihale ilanlari" or "istisna ihale ilanlari" or
            "kapsam disi ihale ilanlari" => Initial,
        "duzeltme ilani" or "ihale duzeltme ilani" or "ihale duzeltme ilanlari" or "cerceve anlasma ihale duzeltme ilanlari" or
            "istisna duzeltme ilanlari" or "kapsam disi duzeltme ilanlari" => Correction,
        "iptal ilani" or "ihale iptal ilani" or "ihale iptal ilanlari" or "cerceve anlasma ihale iptal ilanlari" or
            "istisna iptal ilanlari" or "kapsam disi iptal ilanlari" => Cancellation,
        "sonuc ilani" or "ihale sonuc ilani" or "ihale sonuc ilanlari" or "ihale sonuclari" or
            "munferit sozlesme sonuclarinin ilani" => Outcome,
        _ => null
    };

    internal sealed record Body(string Ikn, string? Type, int Page, int Offset);
    internal sealed record Evidence(Dictionary<string, int> Matches, int? ReferencePage);

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, 150)]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[0-9]{1,2}\. ([a-z ]*(?:ilanlari|ilani|sonuclari))$", RegexOptions.CultureInvariant, 150)]
    private static partial Regex SectionHeading();

    [GeneratedRegex(@"^(?:[0-9]{1,2}[.)-] ?)?(?:ihale kayit numarasi(?: ?\( ?ikn ?\))?|ikn) ?: ?(20[0-9]{2}) ?/ ?([1-9][0-9]{0,8})(?![0-9])", RegexOptions.CultureInvariant, 150)]
    private static partial Regex BodyIdentifier();
}
