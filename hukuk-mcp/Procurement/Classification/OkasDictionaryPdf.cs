using System.Globalization;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed record OkasDictionaryItem(string Description, string ProcurementKind, int PhysicalPage, int RowNumber);

internal static partial class OkasDictionaryPdf
{
    private const int ArchivePageCount = 205;
    private const int ArchiveRowCount = 9_590;
    private const int MaxPageCharacters = 12_000;
    private const string FirstPageFooter = "\nORTAK KAMU ALIMLARI SÖZLÜĞÜ";

    internal static OkasDictionaryItem Read(byte[] bytes, string code)
    {
        try
        {
            using var document = PdfDocument.Open(bytes);
            if (document.NumberOfPages != ArchivePageCount)
                throw Unverified();

            return Find(document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)), code, ArchiveRowCount);
        }
        catch (Exception error) when (error is not (ResearchFailure or OutOfMemoryException or OperationCanceledException))
        {
            throw Unverified();
        }
    }

    internal static OkasDictionaryItem Find(IEnumerable<string> pages, string code, int expectedRows)
    {
        OkasDictionaryItem? selected = null;
        var page = 0;
        var rowNumber = 0;
        foreach (var pageText in pages)
        {
            page++;
            if (pageText.Length is 0 or > MaxPageCharacters)
                throw Unverified();

            var end = page == 1 ? pageText.IndexOf(FirstPageFooter, StringComparison.Ordinal) : -1;
            var text = end < 0 ? pageText : pageText[..end];
            var rows = RowStart().Matches(text);
            if (rows.Count == 0)
                throw Unverified();

            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                if (int.Parse(row.Groups["row"].ValueSpan, CultureInfo.InvariantCulture) != ++rowNumber)
                    throw Unverified();
                if (!row.Groups["code"].ValueSpan.SequenceEqual(code))
                    continue;
                if (selected is not null)
                    throw Unverified();

                var rowEnd = index + 1 == rows.Count ? text.Length : rows[index + 1].Index;
                var body = RegulatorPublicationMarkup.Compact(text[(row.Index + row.Length)..rowEnd]);
                var separator = body.LastIndexOf(' ');
                if (separator is < 1 or > 512 || body[(separator + 1)..] is not ("Mal" or "Hizmet" or "Yapım"))
                    throw Unverified();
                selected = new(body[..separator], body[(separator + 1)..], page, rowNumber);
            }
        }

        if (rowNumber != expectedRows)
            throw Unverified();
        return selected ?? throw new ResearchFailure("okas-code-not-found", ResearchMessages.Get(ResearchMessages.OkasCodeNotFound));
    }

    internal static ResearchFailure Unverified() =>
        new("okas-archive-unverified", ResearchMessages.Get(ResearchMessages.OkasArchiveIdentity));

    [GeneratedRegex(@"^[ \t]*(?<row>[1-9][0-9]{0,4})[ \t]+(?<code>[0-9]{8,10})[ \t]+",
        RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.NonBacktracking)]
    private static partial Regex RowStart();
}
