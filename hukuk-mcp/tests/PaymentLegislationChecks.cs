using System.Text;
using AcikDava.HukukMcp;

internal static class PaymentLegislationChecks
{
    internal static void Run()
    {
        var broad = new SearchRequest(PaymentLegislationClient.Source, "odeme hizmetleri", 1, new());
        var all = PaymentLegislationCatalog.Find(broad);
        if (all.Length != 3)
            throw new InvalidOperationException("The selected payment legislation catalogue changed unexpectedly.");

        var filtered = broad with { Filters = new(From: "2022-01-01", IssueNumber: 33124) };
        var amendment = PaymentLegislationCatalog.Find(filtered).Single();
        if (amendment.AmendsIssue != 31676)
            throw new InvalidOperationException("The publication filter selected the wrong payment regulation.");

        var html = $"""
            <html><body>
            <p>31 Aralık 2025 ÇARŞAMBA</p><p>Resmî Gazete</p><p>Sayı : 33124</p>
            <p>Türkiye Cumhuriyet Merkez Bankasından:</p><p>{amendment.Title}</p>
            <p>MADDE 1- 1/12/2021 tarihli ve 31676 sayılı Resmî Gazete’de yayımlanan Yönetmeliğin 83 üncü maddesi.</p>
            </body></html>
            """;
        var gazetteEncoding = CodePagesEncodingProvider.Instance.GetEncoding(1254)!;
        PaymentLegislationEvidence.Verify(amendment, gazetteEncoding.GetBytes(html), CancellationToken.None);
        try
        {
            var conflicting = Encoding.UTF8.GetBytes(html.Replace("33124", "31199", StringComparison.Ordinal));
            PaymentLegislationEvidence.Verify(amendment, conflicting, CancellationToken.None);
            throw new InvalidOperationException("A mismatched Gazette publication was accepted.");
        }
        catch (ResearchFailure error) when (error.Code == "source-changed")
        {
        }

        var statute = PaymentLegislationCatalog.Find(broad with { Query = "6493" }).Single();
        PaymentLegislationEvidence.ValidateLawHeader(statute,
            $"{statute.Title} Kanun Numarası : 6493 Kabul Tarihi : 20/6/2013 " +
            "Yayımlandığı Resmî Gazete : Tarih : 27/6/2013 Sayı : 28690");
        Console.WriteLine("TCMB payment legislation OK · exact identity, edition, publication filters and legacy encoding");
    }
}
