using System.IO.Compression;
using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class ConsumerCouncilChecks
{
    private const string DataPath = "/data/5d43eb8913b8764330655321/";

    internal static void Run()
    {
        ConsumerCouncilClient.Validate(ConsumerCouncilClient.Source, "2026", 1, new SearchFilters());
        ConsumerCouncilClient.Validate(ConsumerCouncilClient.Source, "toplantı 30", 1, new SearchFilters());

        var meetings = ConsumerCouncilIndex.Read(Encoding.UTF8.GetBytes($"""
            <a href="{DataPath}30.%20Toplanti.pdf">30</a>
            <a href="{DataPath}30.%20Toplanti.pdf">.Tüketici Konseyi Kararları, 2026 Yılı</a>
            <a href="{DataPath}28.%20Toplanti.docx">28. Tüketici Konseyi Kararları, 2024 Yılı</a>
            <a href="{DataPath}9.%20Toplanti.doc">9. Tüketici Konseyi Kararları, 2005 Yılı</a>
            <a href="https://example.invalid{DataPath}31.pdf">31. Tüketici Konseyi Kararları, 2027 Yılı</a>
            <a href="{DataPath}31.pdf?external=1">31. Tüketici Konseyi Kararları, 2027 Yılı</a>
            """), new Uri(ConsumerCouncilClient.IndexUrl));
        if (meetings.Count != 3 || meetings.All(meeting => meeting.Year != "2026") ||
            meetings.Single(meeting => meeting.Year == "2005").Format != ConsumerCouncilIndex.LegacyWord)
            throw new Exception("Expected one record from split index links and no unapproved links.");

        var latest = meetings.Single(meeting => meeting.Year == "2026");
        var pdf = CreatePdf();
        var recommendation = ConsumerCouncilPublication.Read(latest, pdf, CancellationToken.None);
        if (recommendation is not { MeetingDate: var date, DocumentType: "consumer-council-recommendations" } ||
            date != new DateOnly(2026, 9, 29) || recommendation.Sha256.Length != 64)
            throw new Exception("Expected the publication's meeting date and recommendation label.");

        var older = meetings.Single(meeting => meeting.Year == "2024");
        var docx = CreateWord();
        var minutes = ConsumerCouncilPublication.Read(older, docx, CancellationToken.None);
        if (minutes.DocumentType != "consumer-council-minutes" || minutes.MeetingDate != new DateOnly(2024, 9, 4))
            throw new Exception("Expected the Word publication's meeting date and minutes label.");

        try
        {
            ConsumerCouncilPublication.Read(latest with { Number = "31" }, pdf, CancellationToken.None);
            throw new Exception("Mismatched meeting identity was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed")
        {
        }

        Console.WriteLine("Consumer council OK · same-host index links · PDF and DOCX identity · minutes and recommendations");
    }

    private static byte[] CreatePdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        page.AddText("30. TUKETICI KONSEYI KARARLARI", 12, new PdfPoint(30, 700), font);
        page.AddText("(29.09.2026)", 12, new PdfPoint(30, 680), font);
        return builder.Build();
    }

    private static byte[] CreateWord()
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        using (var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
            writer.Write("""
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body>
                    <w:p><w:r><w:t>28. TÜKETİCİ KONSEYİ TUTANAK</w:t></w:r></w:p>
                    <w:p><w:r><w:t>(04 EYLÜL 2024)</w:t></w:r></w:p>
                  </w:body>
                </w:document>
                """);
        return bytes.ToArray();
    }
}
