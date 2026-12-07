using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class IneboluSaleArchiveChecks
{
    private const string Archive = "https://inebolu.adalet.gov.tr/Arsiv/duyuru-2022";
    private const string Attachment = "https://rayp.adalet.gov.tr/resimler/157/dosya/2022-29-satis08-08-202211-24-am.pdf";
    private const string Label = "<span>08.08.2022</span><span>İnebolu Satış Memurluğu 2022/29 Satış Taşınmazın Açık Artırma İlanı</span>";

    internal static void Run()
    {
        var result = Parse($"<a href='{Attachment}'>{Label}</a><p>Omitted private context.</p>");
        var notice = result.Documents.Single();
        if (notice is not { KararNo: "2022/29", Text.Length: 0, Sha256.Length: 0, DecisionDate.Length: 0, Url: Attachment } ||
            notice.Details?["publicationDate"] != "2022-08-08" || notice.Details["propertyKind"] != "immovable" ||
            notice.Details["archiveUrl"] != Archive)
            throw new InvalidOperationException("Inebolu archive must return only the published notice metadata and attachment link.");

        if (Parse("<a href='https://rayp.adalet.gov.tr/other.pdf'>08.08.2022 Other item 2022/29</a>") is not
            { Total: 0, TotalKnown: false, IncompleteReason.Length: > 0 })
            throw new InvalidOperationException("An archive front-page miss cannot prove a notice is absent.");

        Expect("source-changed", () => Parse($"<a href='{Attachment.Replace("rayp.adalet.gov.tr", "example.invalid", StringComparison.Ordinal)}'>{Label}</a>"));
        Expect("source-changed", () => Parse($"<a href='{Attachment.Replace("2022-29", "2022-31", StringComparison.Ordinal)}'>{Label}</a>"));
        Expect("source-changed", () => Parse($"<a href='{Attachment}'>{Label.Replace("08.08.2022", "08.08.2021", StringComparison.Ordinal)}</a>"));
        Expect("source-changed", () => Parse($"<a href='{Attachment}'>{Label}</a><a href='{Attachment}'>{Label}</a>"));
        CheckLegacyNames();

        using var input = JsonDocument.Parse("""{"source":"inebolu-sale-archive","query":"2022 | 2022/29"}""");
        var request = SearchRequest.Parse(input.RootElement);
        if (request.Source != IneboluSaleArchiveClient.Source || request.Query != "2022 | 2022/29")
            throw new InvalidOperationException("Inebolu archive query routing did not preserve the official identifiers.");
        Expect("invalid-query", () => ProcurementSearchClient.Validate(IneboluSaleArchiveClient.Source, "2026 | 2022/29", 1, new()));
        Expect("unsupported-filter", () => ProcurementSearchClient.Validate(IneboluSaleArchiveClient.Source, "2022 | 2022/29", 2, new()));
        Console.WriteLine("Inebolu sale archive OK · exact archival notice metadata · date-bound legacy attachment names · bounded absence");
    }

    private static void CheckLegacyNames()
    {
        const string root = "https://rayp.adalet.gov.tr/resimler/157/dosya/";
        const string oldNumeric = root + "2021-1619-08-202113-47.pdf";
        const string oldUdf = root + "2021-13ilanudf10-08-20219-45-am.pdf";
        if (ParseLegacy(oldNumeric, "2021/16", "19.08.2021").Documents.Single().Url != oldNumeric ||
            ParseLegacy(oldUdf, "2021/13", "10.08.2021").Documents.Single().Url != oldUdf)
            throw new InvalidOperationException("Historic attachments require the same case number and exact publication date.");
        Expect("source-changed", () => ParseLegacy(oldNumeric, "2021/161", "9.08.2021"));
        Expect("source-changed", () => ParseLegacy(oldNumeric, "2021/16", "20.08.2021"));
        Expect("source-changed", () => ParseLegacy(oldUdf, "2021/1", "10.08.2021"));
        Expect("source-changed", () => ParseLegacy(oldUdf + "?attachment=1", "2021/13", "10.08.2021"));
    }

    private static SearchPage ParseLegacy(string url, string number, string day) =>
        IneboluSaleArchiveClient.Read(
            Encoding.UTF8.GetBytes($"<a href='{url}'>{day} İnebolu Satış Memurluğu {number} Satış Taşınmazın Açık Artırma İlanı</a>"),
            new Uri("https://inebolu.adalet.gov.tr/Arsiv/duyuru-2021"), "2021", number, DateTimeOffset.UnixEpoch);

    private static SearchPage Parse(string html) => IneboluSaleArchiveClient.Read(Encoding.UTF8.GetBytes(html),
        new Uri(Archive), "2022", "2022/29", DateTimeOffset.UnixEpoch);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected Inebolu archive failure {code}.");
    }
}
