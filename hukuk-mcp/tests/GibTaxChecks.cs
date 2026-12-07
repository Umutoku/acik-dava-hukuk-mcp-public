using System.Text.Json;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class GibTaxChecks
{
    internal static void Run()
    {
        var rulingSearch = new SearchRequest(GibTaxSearchClient.Source, "konaklama vergisi", 1,
            new SearchFilters(LawNumber: "6802", From: "2026-11-01", To: "2026-11-10"));
        var ruling = GibTaxCatalogue.Find(rulingSearch).Single();
        if (ruling.Kind != GibTaxCatalogue.Ruling || ruling.IsoDate != "2026-11-04" ||
            GibTaxCatalogue.Find(rulingSearch with { Filters = new SearchFilters(LawNumber: "193") }).Length != 0)
            throw new Exception("GİB local law and date filter mismatch.");

        const string body = "Gelir İdaresi Başkanlığı tarafından yayımlanan vergi görüşünün kamuya açık metni. " +
            "Vergi türü, işlem zamanı ve ilgili düzenlemeler metin içinde birlikte değerlendirilir. Bu içerik yalnız sentetik duyuru biçimini ve satır sınırlarını doğrular.";
        var extracted = GibTaxPublishedText.Read(ruling, SyntheticPublication(ruling, body), CancellationToken.None);
        if (extracted.Preview != body)
            throw new Exception("Unexpected GİB special ruling preview boundary.");
        ExpectChanged(() => GibTaxPublishedText.Read(ruling, SyntheticPublication(ruling, body, date: "2026-11-05"), CancellationToken.None));
        ExpectChanged(() => GibTaxPublishedText.Read(ruling, SyntheticPublication(ruling, body, number: ruling.Number + "0"), CancellationToken.None));
        ExpectChanged(() => GibTaxPublishedText.Read(ruling, SyntheticPublication(ruling, body, deleted: true), CancellationToken.None));
        ExpectChanged(() => GibTaxPublishedText.Read(ruling, SyntheticPublication(ruling, body, link: "https://gib.gov.tr/mevzuat/kanun/445/ozelge/39149"), CancellationToken.None));
        ExpectChanged(() => GibTaxPublishedText.Read(ruling, "<script>Gelir İdaresi Başkanlığı</script>"u8.ToArray(), CancellationToken.None));

        var circular = GibTaxCatalogue.Find(new(GibTaxSearchClient.Source, "YMM/2026-1", 1, new())).Single();
        if (GibTaxPublishedText.Read(circular, SyntheticPublication(circular, body), CancellationToken.None).Preview != body)
            throw new Exception("Unexpected GİB circular preview boundary.");

        var statute = GibTaxCatalogue.Find(new(GibTaxSearchClient.Source, "193", 1, new())).Single();
        if (!GibTaxPublishedText.Read(statute, SyntheticLaw("10700"), CancellationToken.None).Preview.Contains("Madde 1", StringComparison.Ordinal))
            throw new Exception("MBS statute preview is missing article text.");
        ExpectChanged(() => GibTaxPublishedText.Read(statute, SyntheticLaw("10701"), CancellationToken.None));
        Console.WriteLine("GIB tax publications OK · sample law/date/type filters · exact PDF and public API identifiers · unpublished response rejected");
    }

    private static byte[] SyntheticPublication(GibTaxPublication publication, string body,
        string? number = null, string? date = null, bool deleted = false, string? link = null) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            status = 200,
            resultContainer = new Dictionary<string, object?>
            {
                ["id"] = publication.AgencyId,
                ["status"] = 2,
                ["deleted"] = deleted,
                ["siteLink"] = link ?? publication.Address,
                ["kanunNo"] = publication.LawNumber,
                ["kanunTitle"] = publication.LawTitle,
                ["title"] = publication.Title,
                [publication.Kind + "No"] = number ?? publication.Number,
                [publication.Kind + "Tarih"] = (date ?? publication.IsoDate) + "T00:00:00",
                ["description"] = $"<p>{body}</p><script>PRIVATE_SENTINEL</script>"
            }
        });

    private static byte[] SyntheticLaw(string officialGazetteNumber)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        var lines = new[]
        {
            "GELIR VERGISI KANUNU",
            "Kanun Numarasi : 193",
            "Yayimlandigi Resmi Gazete : Tarih: 6/1/1961 Sayi: " + officialGazetteNumber,
            "Madde 1 - Sentetik kanun metni."
        };
        for (var index = 0; index < lines.Length; index++)
            page.AddText(lines[index], 12, new PdfPoint(30, 700 - index * 18), font);
        return builder.Build();
    }

    private static void ExpectChanged(Action action)
    {
        try
        {
            action();
            throw new Exception("GİB mismatched or incomplete evidence was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed")
        {
        }
    }
}
