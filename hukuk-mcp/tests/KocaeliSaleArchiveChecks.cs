using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class KocaeliSaleArchiveChecks
{
    private const string Query = "Kocaeli 1 | 2025/26 | 2026-02-17";
    private const string Pdf = "https://webdosya.csb.gov.tr/v2/kocaeli/2026/02/EK-1_-3-17-02-2026-20260218095758.pdf";
    private const string Title = "Kocaeli 1. Sulh Hukuk Mahkemesi Satış Memurluğunun 2025/26 sayılı taşınmazın satışı yapılacaktır...";

    internal static void Run()
    {
        using var request = JsonDocument.Parse("""{"source":"kocaeli-sale-archive","query":"Kocaeli 1 | 2025/26 | 2026-02-17","page":10}""");
        var parsed = SearchRequest.Parse(request.RootElement);
        Check(parsed.Page == 10 && KocaeliSaleArchiveClient.Address(1).AbsoluteUri == "https://kocaeli.csb.gov.tr/duyurular" &&
            KocaeliSaleArchiveClient.Address(10).AbsoluteUri == "https://kocaeli.csb.gov.tr/duyurular/10", "bounded routes");
        var document = Read(Page(Card() + Card(title: Title.Replace("Kocaeli 1.", "Kocaeli 2.", StringComparison.Ordinal)) +
            Card(date: "18 Şubat 2026"))).Documents.Single();
        Check(document is { Court: "Kocaeli 1. Sulh Hukuk Mahkemesi", KararNo: "2025/26", DecisionDate: "", Text: "", Url: Pdf } &&
            document.Details?["publicationDate"] == "2026-02-17" && document.Details["publicationStatus"] == "metadata-only",
            "exact index metadata only");
        Check(Read(Page(Card(date: "18 Şubat 2026"))).Documents.Count == 0, "wrong publication date isolated");
        Check(Read(Page(Card(title: "Kocaeli 1. Sulh Hukuk Mahk. Satış Mem. 2025/26 Satış..."))).Documents.Count == 0,
            "unsupported property kind isolated");
        Changed(() => Read(Page(Card() + Card())));
        Changed(() => Read(Page(Card(href: "https://outside.invalid/v2/kocaeli/2026/02/source.pdf"))));
        Changed(() => Read(Page(Card(href: Pdf + "?ignored=1"))));
        Changed(() => Read(Page(Card(), "Duyurular / Sayfa: 9")));
        Check(KocaeliSaleArchiveClient.Locator("Kocaeli 1 | 2025/26 | 2026-02-31") is null, "invalid date rejected");
        Console.WriteLine("Kocaeli sale archive OK · exact court/case/date · bounded page · Ministry PDF reference only");
    }

    private static SearchPage Read(string html) => KocaeliSaleArchiveClient.Read(Encoding.UTF8.GetBytes(html), 10,
        KocaeliSaleArchiveClient.Locator(Query)!, DateTimeOffset.UnixEpoch);

    private static string Card(string title = Title, string date = "17 Şubat 2026", string href = Pdf) =>
        $"""<a class="duyurular-category-card-wrapper" href="{href}"><div class="duyurular-category-card-body-wrapper"><span>{date}</span><p>{title}</p></div></a>""";

    private static string Page(string cards, string heading = "Duyurular / Sayfa: 10") =>
        $"<h4>{heading}</h4>{cards}";

    private static void Changed(Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == "source-changed") { return; }
        throw new InvalidOperationException("Expected changed source.");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Kocaeli archive check failed: " + name);
    }
}
