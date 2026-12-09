using System.Security.Cryptography;
using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class DirectProcurementPdfPreviewChecks
{
    private const string Dtn = "26DT12345";
    private const string Body = "SENTINEL_BODY_MUST_NOT_BE_RETURNED";
    private const string Cover = """
        Dogrudan Temin Bilgileri
        Dogrudan Temin Numarasi: 26DT12345
        Isin Adi: Sentetik ornek
        Brans Kodlari (OKAS) 30232100,
        454541001
        Tekliflerin Verilecegi Son Tarih
        ve Saat 17.06.202610:00
        Dogrudan Temin Durumu Dogrudan Temin Duyurusu Yayimlanmis
        Birim Fiyat Teklif Cetveli
        SENTINEL_BODY_MUST_NOT_BE_RETURNED
        """;
    private const string ResultCover = """
        DOGRUDAN TEMIN SONUC DUYURUSU
        Ornek Kurum
        Dogrudan Temin Kayit
        Numarasi : 26DT12345
        1- Dogrudan Teminin
        a) Tarihi : 27.09.2026 10:30
        b) Kapsami : 4734 Kapsaminda
        2- Sozlesmenin/Alimin
        a) Tarihi : 30.09.2026 11:35
        SENTINEL_BODY_MUST_NOT_BE_RETURNED
        """;

    internal static void Run(string directory)
    {
        var evidence = DirectProcurementPdfEvidence.ReadFirstPage(Cover, Dtn.ToLowerInvariant());
        if (evidence.Dtn != Dtn || evidence.NoticeType != MebDirectProcurementClient.Announcement ||
            evidence.OkasCodes is not ["30232100", "454541001"] ||
            evidence.SubmissionDeadlineLocal != new DateTime(2026, 6, 17, 10, 0, 0) || evidence.ProcurementDateLocal is not null)
            throw new InvalidOperationException("Direct procurement PDF did not verify exact cover metadata.");
        var resultEvidence = DirectProcurementPdfEvidence.ReadFirstPage(ResultCover, Dtn);
        if (resultEvidence.Dtn != Dtn || resultEvidence.NoticeType != MebDirectProcurementClient.ResultAnnouncement ||
            resultEvidence.ProcurementDateLocal != new DateTime(2026, 9, 27, 10, 30, 0) ||
            resultEvidence.OkasCodes is not null || resultEvidence.SubmissionDeadlineLocal is not null)
            throw new InvalidOperationException("Direct procurement result used the wrong date or announcement fields.");

        var legacyResultCover = ResultCover
            .Replace("Temin Kayit", "Tem\0n Kayit", StringComparison.Ordinal)
            .Replace("Teminin", "Tem\0n\0n", StringComparison.Ordinal)
            .Replace("Sozlesmenin", "Sozlesmen\0n", StringComparison.Ordinal)
            .Replace("Tarihi : 27.", "Tar\0h\0 : 27.", StringComparison.Ordinal);
        if (DirectProcurementPdfEvidence.ReadFirstPage(legacyResultCover, Dtn) != resultEvidence)
            throw new InvalidOperationException("Legacy PDF font substitutions in fixed labels changed result metadata.");
        Reject(legacyResultCover.Replace(Dtn, "26DT1234\0", StringComparison.Ordinal));
        Reject(legacyResultCover.Replace("10:30", "10:3\0", StringComparison.Ordinal));
        Reject(legacyResultCover.Replace("27.09.", "\0" + "7.09.", StringComparison.Ordinal));
        Reject(legacyResultCover.Replace("Kayit", "Kay\0t", StringComparison.Ordinal));

        Reject(Cover, "26DT12346");
        Reject(Cover.Replace("30232100", "302321OO", StringComparison.Ordinal));
        Reject(Cover.Replace("454541001", "30232100", StringComparison.Ordinal));
        Reject(Cover.Replace("17.06.", "31.06.", StringComparison.Ordinal));
        Reject(Cover.Replace("Duyurusu Yayimlanmis", "Iptal Edilmis", StringComparison.Ordinal));
        Reject(Cover + "\nDogrudan Temin Numarasi: 26DT12346");
        Reject(ResultCover, "26DT12346");
        Reject(ResultCover.Replace("27.09.2026", "31.09.2026", StringComparison.Ordinal));
        Reject(ResultCover.Replace("a) Tarihi : 27.09.2026 10:30", "b) Diger", StringComparison.Ordinal));
        Reject(ResultCover + "\nDogrudan Temin Kayit Numarasi : 26DT12346");
        Reject(ResultCover + "\nDOGRUDAN TEMIN SONUC DUYURUSU");
        Reject(ResultCover + "\n" + Cover);

        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "cover.pdf");
        var bytes = CreatePdf(Cover);
        File.WriteAllBytes(path, bytes);
        var args = new[] { DirectProcurementPdfPreview.Command, "--approve-pdf", path, "--dtn", Dtn };
        using var output = new StringWriter();
        using var errors = new StringWriter();
        if (DirectProcurementPdfPreview.Run(args, output, errors) != 0 || errors.ToString().Length != 0)
            throw new InvalidOperationException("Approved direct procurement PDF CLI failed.");
        var json = output.ToString();
        using var result = JsonDocument.Parse(json);
        if (result.RootElement.GetProperty("sha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(bytes)) ||
            result.RootElement.GetProperty("pdfPage").GetInt32() != 1 ||
            result.RootElement.TryGetProperty("procurementDateLocal", out _) ||
            json.Contains(Body, StringComparison.Ordinal) || json.Contains(path, StringComparison.Ordinal))
            throw new InvalidOperationException("The PDF projection leaked unsupported fields or changed the proof.");
        var resultPath = Path.Combine(directory, "result.pdf");
        var resultBytes = CreatePdf(ResultCover);
        File.WriteAllBytes(resultPath, resultBytes);
        args[2] = resultPath;
        using var resultOutput = new StringWriter();
        if (DirectProcurementPdfPreview.Run(args, resultOutput, errors) != 0 || errors.ToString().Length != 0)
            throw new InvalidOperationException("Approved direct procurement result PDF CLI failed.");
        var resultJson = resultOutput.ToString();
        using var resultDocument = JsonDocument.Parse(resultJson);
        if (resultDocument.RootElement.GetProperty("proof").GetString() != "approved-local-ekap-direct-procurement-result" ||
            resultDocument.RootElement.GetProperty("sha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(resultBytes)) ||
            resultDocument.RootElement.GetProperty("procurementDateLocal").GetString() != "2026-09-27T10:30:00" ||
            resultDocument.RootElement.TryGetProperty("okasCodes", out _) ||
            resultDocument.RootElement.TryGetProperty("submissionDeadlineLocal", out _) ||
            resultJson.Contains(Body, StringComparison.Ordinal) || resultJson.Contains(resultPath, StringComparison.Ordinal))
            throw new InvalidOperationException("The result projection leaked non-künye data or changed the proof.");
        args[2] = "relative.pdf";
        if (DirectProcurementPdfPreview.Run(args, TextWriter.Null, TextWriter.Null) != 2)
            throw new InvalidOperationException("Relative paths were accepted.");
        Console.WriteLine("Direct procurement PDF OK · separate announcement and result evidence · exact DTN, dates and digest · local approval");
    }

    private static void Reject(string cover, string dtn = Dtn)
    {
        try
        {
            DirectProcurementPdfEvidence.ReadFirstPage(cover, dtn);
        }
        catch (ResearchFailure failure) when (failure.Code == "identity-unverified")
        {
            return;
        }
        throw new InvalidOperationException("Unverified direct procurement cover was accepted.");
    }

    private static byte[] CreatePdf(string firstPage)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var y = 750;
        using var lines = new StringReader(firstPage);
        while (lines.ReadLine() is { } line)
        {
            page.AddText(line, 12, new PdfPoint(30, y), font);
            y -= 24;
        }
        return builder.Build();
    }
}
