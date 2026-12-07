using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static class OfficialDecisionPdfReader
{
    internal static OfficialPublicDocument Read(string source, string text)
    {
        // Only labelled metadata in the first page is eligible. The extracted text is a preview.
        var secondPage = text.IndexOf("[Sayfa 2]", StringComparison.Ordinal);
        var header = text[..Math.Min(secondPage < 0 ? text.Length : secondPage, 4500)];
        string Field(string pattern)
        {
            var m = Regex.Match(header, pattern, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : throw Unrecognized();
        }
        if (source == "competition")
        {
            var number = Field(@"\bKarar\s+Sayısı\s*:\s*([0-9]{2,4}-[0-9]+/[0-9]+-[0-9]+)\b");
            var date = Field(@"\bKarar\s+Tarihi\s*:\s*([0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\b");
            return new("Rekabet Kurulu · " + number, "board-decision", number, Date(date, ["d.M.yyyy", "d/M/yyyy"]),
                "TUR", "decision-pdf-preview", Preview(text));
        }
        var french = Regex.IsMatch(header, @"\b(?:AFFAIRE|Requête)\b", RegexOptions.IgnoreCase);
        var numberPattern = @"([0-9]{1,6}/[0-9]{2}(?:\s*(?:,|and|et)\s*[0-9]{1,6}/[0-9]{2})*)";
        var application = Field((french ? @"Requêtes?" : @"Applications?") + @"\s+(?:nos?\.?|n[°º]s?)\s*" + numberPattern + @"(?![0-9/])");
        var kind = Field(french ? @"(?m)^\s*(ARRÊT|DÉCISION)\s*$" : @"(?m)^\s*(JUDGMENT|DECISION)\s*$");
        var decisionDate = Field(@"(?m)^\s*([0-9]{1,2}\s+\p{L}+\s+[0-9]{4})\s*$");
        return new("HUDOC · " + application, kind is "ARRÊT" or "JUDGMENT" ? "judgment" : "decision", application,
            Date(decisionDate, ["d MMMM yyyy"], french ? "fr-FR" : "en-GB"), french ? "FRA" : "ENG",
            "original-or-translation-unverified", Preview(text));
    }
}
