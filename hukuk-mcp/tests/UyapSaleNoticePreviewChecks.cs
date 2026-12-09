using System.Security.Cryptography;
using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class UyapSaleNoticePreviewChecks
{
    private const string Issuer = "Sakarya Sulh Hukuk Mahkemeleri Satış Memurluğu";
    private const string CaseNumber = "2025/130";
    private const string BodyMarker = "FORBIDDEN_SYNTHETIC_PROPERTY_MARKER";
    private const string Page = """
        Ornek No: 53*
        T.C.
        SAKARYA
        SULH HUKUK MAHKEMELERI SATIS MEMURLUGU
        2025/130 SATIS
        TASINMAZIN ELEKTRONIK SATIS ORTAMINDA ACIK ARTIRMA ILANI
        FORBIDDEN_SYNTHETIC_PROPERTY_MARKER
        1. Artirma
        Baslangic Tarih ve Saati : 03/03/2026 - 13:43
        Bitis Tarih ve Saati : 10/03/2026 - 13:43
        2.Artirma
        Baslangic Tarih ve Saati : 31/03/2026 - 13:43
        Bitis Tarih ve Saati : 07/04/2026 - 13:43
        """;

    internal static void Run(string directory)
    {
        var identity = UyapSaleNoticeEvidence.ReadFirstPage(Page, Issuer, CaseNumber);
        Require(identity.Windows is [{ Round: 1 }, { Round: 2 }] &&
            identity.Windows[0].StartsAt == new DateTime(2026, 3, 3, 13, 43, 0) &&
            identity.Windows[1].EndsAt == new DateTime(2026, 4, 7, 13, 43, 0), "dates and round boundaries");
        const string issuerWithOrdinal = "HATAY 4. (SULH HUKUK MAH.) SATIS MEMURLUGU";
        var alternate = Page.ReplaceLineEndings("\n").Replace("SAKARYA\nSULH HUKUK MAHKEMELERI SATIS MEMURLUGU",
            "HATAY\n4. (SULH HUKUK MAH.) SATIS MEMURLUGU", StringComparison.Ordinal);
        Require(UyapSaleNoticeEvidence.ReadFirstPage(alternate, issuerWithOrdinal, CaseNumber).Issuer == issuerWithOrdinal,
            "documented court abbreviation and ordinal");
        Changed(Page.Replace("53*", "54*", StringComparison.Ordinal));
        Changed(Page.Replace("SAKARYA", "KOCAELI", StringComparison.Ordinal));
        Changed(Page.Replace("2025/130", "2025/131", StringComparison.Ordinal));
        Changed(Page.Replace("31/03", "31/02", StringComparison.Ordinal));
        Changed(Page.Replace("31/03", "04/03", StringComparison.Ordinal));
        Changed(Page + "\n2. Artirma");

        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "notice.pdf");
        var pdfBytes = Pdf(Page);
        File.WriteAllBytes(path, pdfBytes);
        var arguments = new[] { UyapSaleNoticePreview.Command, "--approve-pdf", path, "--issuer", Issuer, "--case", CaseNumber };
        using var output = new StringWriter();
        using var errors = new StringWriter();
        Require(UyapSaleNoticePreview.Run(arguments, output, errors) == 0 && errors.ToString().Length == 0, "local CLI with an explicitly approved PDF");
        var json = output.ToString();
        using var data = JsonDocument.Parse(json);
        Require(data.RootElement.GetProperty("caseNumber").GetString() == CaseNumber &&
            data.RootElement.GetProperty("sha256").GetString() == Convert.ToHexStringLower(SHA256.HashData(pdfBytes)) &&
            !json.Contains(BodyMarker, StringComparison.Ordinal) && !json.Contains(path, StringComparison.Ordinal),
            "public metadata and fingerprint only");

        arguments[2] = "relative.pdf";
        using var rejected = new StringWriter();
        Require(UyapSaleNoticePreview.Run(arguments, TextWriter.Null, rejected) == 2 &&
            rejected.ToString().Contains("invalid-parameters", StringComparison.Ordinal), "relative paths rejected");
        Console.WriteLine("UYAP sale notice preview OK · local Form 53 issuer/case and two auction windows · private body omitted");
    }

    private static byte[] Pdf(string text)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var y = 750;
        using var lines = new StringReader(text);
        while (lines.ReadLine() is { } line)
        {
            page.AddText(line, 12, new PdfPoint(30, y), font);
            y -= 24;
        }
        return builder.Build();
    }

    private static void Changed(string text)
    {
        try { UyapSaleNoticeEvidence.ReadFirstPage(text, Issuer, CaseNumber); }
        catch (ResearchFailure failure) when (failure.Code == "source-changed") { return; }
        throw new InvalidOperationException("Unverified Form 53 was accepted.");
    }

    private static void Require(bool condition, string test)
    {
        if (!condition)
            throw new InvalidOperationException($"Form 53 fixture failed: {test}.");
    }
}
