using System.Security.Cryptography;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class DenizliTenderNoticeChecks
{
    private const string Ikn = "2026/12345";
    private const string Source = "https://www.denizli.bel.tr/haber-detay-123?tip=ihale";
    private const string UnrelatedText = "SENTINEL_INTERNAL_BODY";
    private const string DeadlineRow = "<tr><td>Son teklif verme tarihi ve saati</td><td>:</td><td>14.12.2026 - 10:45</td></tr>";
    private const string AuctionClause = "<p>7- Önceki madde.<br><strong>8-&nbsp;</strong>Teklifler, ihale tarih ve saatine kadar EKAP üzerinden gönderilecektir.</p>";
    private static readonly DateTime AuctionTime = new(2026, 12, 14, 11, 0, 0);

    internal static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "public-notice.html");
        File.WriteAllText(path, Notice(DeadlineRow));
        using var result = RunPreview(path);
        var item = result.RootElement;
        if (item.GetProperty("issuer").GetString() != "Denizli Büyükşehir Belediyesi" ||
            item.GetProperty("ikn").GetString() != Ikn || item.GetProperty("title").GetString() != "Konaklama hizmeti alımı" ||
            item.GetProperty("sourceUrl").GetString() != Source || item.GetProperty("publishedOn").GetString() != "2026-11-23" ||
            item.GetProperty("auctionLocal").GetDateTime() != AuctionTime ||
            item.GetProperty("submissionDeadlineLocal").GetDateTime() != new DateTime(2026, 12, 14, 10, 45, 0) ||
            item.GetProperty("submissionDeadlineEvidence").GetString() != "explicit-deadline-field" ||
            item.GetProperty("sha256").GetString() != Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) ||
            item.GetProperty("networkRequested").GetBoolean() || item.GetRawText().Contains(UnrelatedText, StringComparison.Ordinal))
            throw new InvalidOperationException("The municipality notice did not project the expected deadline and provenance.");

        File.WriteAllText(path, Notice(clause: AuctionClause));
        using var tiedResult = RunPreview(path);
        if (tiedResult.RootElement.GetProperty("submissionDeadlineLocal").GetDateTime() != AuctionTime ||
            tiedResult.RootElement.GetProperty("submissionDeadlineEvidence").GetString() != "clause-8-auction-time")
            throw new InvalidOperationException("The explicit article 8 tie to auction time was missed.");

        File.WriteAllText(path, Notice(clause: "<p>9- İhale tarih ve saatine kadar bilgi gönderilecektir.</p>"));
        using var unknownResult = RunPreview(path);
        if (unknownResult.RootElement.GetProperty("auctionLocal").GetDateTime() != AuctionTime ||
            unknownResult.RootElement.GetProperty("submissionDeadlineLocal").ValueKind != JsonValueKind.Null ||
            unknownResult.RootElement.GetProperty("submissionDeadlineEvidence").ValueKind != JsonValueKind.Null)
            throw new InvalidOperationException("An auction timestamp was used as an undocumented deadline.");

        Reject(path, "source-changed", ikn: "2026/12346");
        Reject(path, "invalid-parameters", source: "https://other.example/haber-detay-123?tip=ihale");
        Reject(path, "invalid-parameters", source: Source + "&surplus=true");
        File.WriteAllText(path, Notice(DeadlineRow, AuctionClause));
        Reject(path, "source-changed");
        File.WriteAllText(path, Notice(DeadlineRow.Replace("10:45", "11:15", StringComparison.Ordinal)));
        Reject(path, "source-changed");
        File.WriteAllText(path, Notice().Replace("db-detay__body", "changed-layout", StringComparison.Ordinal));
        Reject(path, "source-changed");
        Console.WriteLine("Municipality notice OK · exact IKN · explicit deadline, tie or unknown · source link, digest and no network");
    }

    private static string Notice(string deadlineRow = "", string clause = "") => $$"""
        <!doctype html><html lang="tr"><head><meta charset="utf-8"></head><body>
        <section id="areaDetayIcerik">
          <div class="db-detay__meta"><span class="db-detay__chip">İHALE</span><time class="db-detay__date">23.11.2026</time></div>
          <article class="db-detay__body">
            <table>
              <tr><td>İhale Kayıt Numarası (İKN)</td><td>:</td><td>{{Ikn}}</td></tr>
              <tr><td>1.1. Adı</td><td>:</td><td>DENİZLİ BÜYÜKŞEHİR BELEDİYE BAŞKANLIĞI</td></tr>
              <tr><td>2.1. Tarih ve Saati</td><td>:</td><td>14.12.2026 - 11:00</td></tr>
              <tr><td>3.1 Adı</td><td>:</td><td>Konaklama hizmeti alımı</td></tr>
              <tr><td>3.2. Niteliği, türü ve miktarı</td><td>:</td><td>Konaklama hizmet alımı</td></tr>
              {{deadlineRow}}
            </table>
            {{clause}}
            <p>{{UnrelatedText}}</p>
          </article>
        </section></body></html>
        """;

    private static string[] Arguments(string path, string source, string ikn) =>
        [DenizliTenderNoticePreview.Command, "--approve-html", path, "--source-url", source, "--ikn", ikn];

    private static JsonDocument RunPreview(string path)
    {
        using var output = new StringWriter();
        using var errors = new StringWriter();
        if (DenizliTenderNoticePreview.Run(Arguments(path, Source, Ikn), output, errors) != 0 || errors.ToString().Length != 0)
            throw new InvalidOperationException("Municipality notice preview failed: " + errors);
        return JsonDocument.Parse(output.ToString());
    }

    private static void Reject(string path, string expectedCode, string source = Source, string ikn = Ikn)
    {
        using var errors = new StringWriter();
        if (DenizliTenderNoticePreview.Run(Arguments(path, source, ikn), TextWriter.Null, errors) != 2)
            throw new InvalidOperationException("An invalid municipality notice was accepted.");
        using var error = JsonDocument.Parse(errors.ToString());
        if (error.RootElement.GetProperty("code").GetString() != expectedCode)
            throw new InvalidOperationException("The notice failure was classified incorrectly: " + errors);
    }
}
