using System.Globalization;
using System.Text.Json;
using AcikDava.HukukMcp;
using ModelContextProtocol.Protocol;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class TradeRegistryGazetteChecks
{
    private const int IssueNumber = 10063;
    private const int PrintedPage = 281;
    private const int NoticeNumber = 5645;
    private const string Marker = "SENTETIK-YALNIZ-YEREL-METIN";
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 0, 0, 0, TimeSpan.Zero);
    private static readonly TradeRegistryGazetteRequest Selection = new(IssueNumber, new(2020, 4, 21), PrintedPage, NoticeNumber);

    internal static async Task Run()
    {
        var directory = Path.Combine(Path.GetTempPath(), "trade-registry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var pdf = Path.Combine(directory, "synthetic.pdf");
            var approvalFile = Path.Combine(directory, "approval.json");
            var sourceBytes = Fixture();
            await File.WriteAllBytesAsync(pdf, sourceBytes);
            var found = TradeRegistryGazettePdf.Verify(pdf, Selection, CancellationToken.None);
            if (found is not { IssueNumber: IssueNumber, PrintedPage: PrintedPage, PhysicalPage: 2, NoticeNumber: NoticeNumber,
                    Verification: "local-pdf-metadata-match" } || found.PublicationDate != Selection.PublicationDate ||
                !LocalEvidenceFile.IsLowerSha256(found.Sha256))
                throw new Exception("The selected notice was not matched to its printed and physical pages.");

            foreach (var mismatch in new[] { Selection with { IssueNumber = 10064 }, Selection with { PrintedPage = 280 },
                Selection with { NoticeNumber = 564 }, Selection with { PublicationDate = new(2020, 4, 20) } })
            {
                Expect("identity-unverified", () => TradeRegistryGazettePdf.Verify(pdf, mismatch, CancellationToken.None));
            }
            var unreadable = Path.Combine(directory, "unreadable.pdf");
            await File.WriteAllBytesAsync(unreadable, "invalid bytes"u8.ToArray());
            Expect("local-document-unreadable", () => TradeRegistryGazettePdf.Verify(unreadable, Selection, CancellationToken.None));
            var blank = new PdfDocumentBuilder();
            blank.AddPage(PageSize.A4);
            await File.WriteAllBytesAsync(unreadable, blank.Build());
            Expect("text-unavailable", () => TradeRegistryGazettePdf.Verify(unreadable, Selection, CancellationToken.None));
            await File.WriteAllBytesAsync(unreadable, Fixture(duplicatePage: true));
            Expect("identity-unverified", () => TradeRegistryGazettePdf.Verify(unreadable, Selection, CancellationToken.None));
            await File.WriteAllBytesAsync(unreadable, Fixture(duplicateNotice: true));
            Expect("identity-unverified", () => TradeRegistryGazettePdf.Verify(unreadable, Selection, CancellationToken.None));

            var clock = new RegistryClock();
            await PreviewAndApproval(pdf, approvalFile, sourceBytes, clock);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
        Console.WriteLine("Trade registry OK · issue/date/printed page/notice on one page · PDF digest · local approval, revocation and one-time exposure");
    }

    private static async Task PreviewAndApproval(string pdf, string approvalFile, byte[] sourceBytes, RegistryClock clock)
    {
        var request = JsonSerializer.Serialize(Selection, LocalSearchRequest.Wire);
        var options = LocalSearchRequest.Wire;
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var cli = TradeRegistryGazetteCommand.PreviewCommand;
        var status = await TradeRegistryGazetteCommand.Run([cli, pdf], new StringReader(request), output, error, clock);
        using (var local = JsonDocument.Parse(output.ToString()))
        {
            if (status != 0 || local.RootElement.GetProperty("approval").ValueKind != JsonValueKind.Null ||
                output.ToString().Contains(Marker, StringComparison.Ordinal) ||
                output.ToString().Contains(Path.GetFileName(pdf), StringComparison.Ordinal))
                throw new Exception("Local preview generated a grant or exposed file details without explicit selection.");
        }
        output.GetStringBuilder().Clear();
        status = await TradeRegistryGazetteCommand.Run([cli, pdf, "--prepare-approval"], new StringReader(request), output, error, clock);
        using var preview = JsonDocument.Parse(output.ToString());
        if (status != 0 || preview.RootElement.GetProperty("approval").Deserialize<TradeRegistryGazetteApproval>(options) is not { } selected)
            throw new Exception("The user-selected preview failed to prepare a grant.");

        void LocalApproval(TradeRegistryGazetteApproval grant) => File.WriteAllText(approvalFile, JsonSerializer.Serialize(grant, options));

        using var empty = JsonDocument.Parse("{}");
        using var unsafeInput = JsonDocument.Parse("""{"path":"C:/other.pdf"}""");
        var gate = new TradeRegistryGazetteTools(approvalFile, clock);
        Expect("needs-review", () => gate.Run(empty.RootElement, CancellationToken.None));
        LocalApproval(selected);
        Expect("invalid-parameters", () => gate.Run(unsafeInput.RootElement, CancellationToken.None));
        File.WriteAllBytes(pdf, Fixture(additionalText: true));
        Expect("needs-review", () => gate.Run(empty.RootElement, CancellationToken.None));
        File.WriteAllBytes(pdf, sourceBytes);
        File.Delete(approvalFile);
        Expect("needs-review", () => gate.Run(empty.RootElement, CancellationToken.None));
        LocalApproval(selected);
        var observed = gate.Run(empty.RootElement, CancellationToken.None);
        if (observed is not { IsError: not true, Content: [TextContentBlock data] } ||
            data.Text.Contains(Marker, StringComparison.Ordinal) || data.Text.Contains(Path.GetFileName(pdf), StringComparison.Ordinal) ||
            JsonSerializer.Deserialize<TradeRegistryGazetteEvidence>(data.Text, options) is not { IssueNumber: IssueNumber, PhysicalPage: 2 })
            throw new Exception("MCP exposed data other than the approved publication metadata.");
        Expect("needs-review", () => gate.Run(empty.RootElement, CancellationToken.None));
        clock.Current = selected.ExpiresAt;
        Expect("needs-review", () => new TradeRegistryGazetteTools(approvalFile, clock).Run(empty.RootElement, CancellationToken.None));
    }

    internal static byte[] Fixture(bool duplicatePage = false, bool duplicateNotice = false, bool additionalText = false)
    {
        var document = new PdfDocumentBuilder();
        var font = document.AddStandard14Font(Standard14Font.Helvetica);
        AddPage(280, NoticeNumber - 1);
        AddPage(PrintedPage, NoticeNumber);
        if (duplicatePage)
            AddPage(PrintedPage, NoticeNumber);
        return document.Build();

        void AddPage(int pageNumber, int notice)
        {
            var page = document.AddPage(PageSize.A4);
            page.AddText("21 Nisan 2020 SAYI : 10063", 11, new PdfPoint(28, 810), font);
            page.AddText("TURKIYE TICARET SICILI GAZETESI", 11, new PdfPoint(215, 810), font);
            page.AddText(FormattableString.Invariant($"SAYFA : {pageNumber}"), 11, new PdfPoint(490, 810), font);
            page.AddText("Tescil basvurusu 01.04.2020", 9, new PdfPoint(31, 765), font);
            page.AddText(FormattableString.Invariant($"Ilan Sira No : {notice}"), 10, new PdfPoint(31, 685), font);
            page.AddText(Marker, 9, new PdfPoint(30, 669), font);
            if (additionalText)
                page.AddText("EK METIN", 9, new PdfPoint(30, 657), font);
            if (duplicateNotice)
                page.AddText(FormattableString.Invariant($"Ilan Sira No : {notice}"), 10, new PdfPoint(310, 570), font);
        }
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new Exception($"Expected trade registry failure {code}.");
    }

    private sealed class RegistryClock : TimeProvider
    {
        internal DateTimeOffset Current { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Current;
    }
}
