using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;

namespace AcikDava.HukukMcp;

internal static class PetitionPdf
{
    private const double Margin = 62;
    private const double PageTop = 778;
    private const double ContentWidth = 471;

    internal static byte[] Write(PetitionParagraph[] paragraphs)
    {
        var (regularPath, boldPath) = FindFonts();
        var document = new PdfDocumentBuilder();
        var regular = document.AddTrueTypeFont(File.ReadAllBytes(regularPath));
        var bold = document.AddTrueTypeFont(File.ReadAllBytes(boldPath));
        var page = document.AddPage(PageSize.A4);
        var y = PageTop;

        foreach (var paragraph in paragraphs)
        {
            var (font, size, before, after) = paragraph.Role switch
            {
                PetitionParagraphRole.Title => (bold, 20d, 0d, 13d),
                PetitionParagraphRole.Heading => (bold, 14d, 9d, 5d),
                PetitionParagraphRole.Subheading => (bold, 11d, 6d, 4d),
                PetitionParagraphRole.Detail => (regular, 9d, 0d, 4d),
                _ => (regular, 11d, 0d, 5d)
            };
            var lines = Wrap(paragraph.Text, page, font, size);
            var leading = size * 1.25;
            var keepNext = paragraph.Role is PetitionParagraphRole.Title or PetitionParagraphRole.Heading or PetitionParagraphRole.Subheading;
            if (y - before - (keepNext ? lines.Length * leading + 24 : leading) < Margin)
                NextPage();
            else
                y -= before;

            foreach (var line in lines)
            {
                if (y - leading < Margin)
                    NextPage();
                page.AddText(line, size, new PdfPoint(Margin, y), font);
                y -= leading;
            }
            y -= after;
        }
        return document.Build();

        void NextPage()
        {
            page = document.AddPage(PageSize.A4);
            y = PageTop;
        }
    }

    private static string[] Wrap(string text, PdfPageBuilder page, PdfDocumentBuilder.AddedFont font, double size)
    {
        var lines = new List<string>();
        var start = 0;
        while (start < text.Length)
        {
            var count = Math.Min(text.Length - start, 106);
            if (start + count < text.Length && char.IsLowSurrogate(text[start + count]))
                count--;
            while (count > 1 && Width(text.Substring(start, count)) > ContentWidth)
            {
                count--;
                if (char.IsLowSurrogate(text[start + count]))
                    count--;
            }
            if (count == 0)
                throw new InvalidDataException();
            if (start + count < text.Length)
            {
                var space = text.AsSpan(start, count).LastIndexOf(' ');
                if (space > 0)
                    count = space;
            }
            lines.Add(text.Substring(start, count));
            start += count;
            while (start < text.Length && text[start] == ' ')
                start++;
        }
        return lines.ToArray();

        double Width(string value) => page.MeasureText(value, size, new PdfPoint(0, 0), font)
            .Max(letter => Math.Max(letter.BoundingBox.Right, letter.EndBaseLine.X));
    }

    private static (string Regular, string Bold) FindFonts()
    {
        if (OperatingSystem.IsWindows())
        {
            var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            var regular = Path.Combine(fonts, "arial.ttf");
            var bold = Path.Combine(fonts, "arialbd.ttf");
            if (File.Exists(regular) && File.Exists(bold))
                return (regular, bold);
        }
        foreach (var directory in new[] { "/usr/share/fonts/truetype/dejavu", "/usr/share/fonts/dejavu", "/usr/local/share/fonts" })
        {
            var regular = Path.Combine(directory, "DejaVuSans.ttf");
            var bold = Path.Combine(directory, "DejaVuSans-Bold.ttf");
            if (File.Exists(regular) && File.Exists(bold))
                return (regular, bold);
        }
        throw PetitionComparison.Error("font-unavailable", ResearchMessages.PetitionFont);
    }
}
