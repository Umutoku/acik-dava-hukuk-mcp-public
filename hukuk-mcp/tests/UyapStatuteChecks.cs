using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class UyapStatuteChecks
{
    private const string Document = "103273";
    private const string Law = "6098";
    private const string GazetteOn = "2011-02-04";
    private const string GazetteNumber = "27836";
    private static readonly CancellationToken Token = CancellationToken.None;

    internal static void Run()
    {
        var request = ReadRequest("""{"lawNumber":"6098","articleFrom":"49","articleTo":"50"}""");
        var tree = UyapStatuteTree.Read(Tree(), request, Token);
        var nodes = UyapArticleSelection.SelectNodes(tree, request);
        if (tree.Title != "SENTETİK KANUN" || tree.PublishedUpdate != "2026-07-31T11:57:47.0000000+00:00" ||
            nodes.Select(node => node.Address).ToArray() is not ["madde 49", "madde 50"] || nodes[0].SectionPath != "Bölüm A")
            throw new Exception("Expected official law, update, section path and consecutive articles.");

        var content = UyapStatuteText.Read(Content(), request, Token);
        if (content.GazetteDate != GazetteOn || content.GazetteNumber != GazetteNumber || content.Version != 5 || content.Sha256.Length != 64)
            throw new Exception("Expected original Gazette citation, content version and checksum.");
        var range = nodes.Select(node => UyapArticleSelection.SelectBody(content, node, request, out _)?.Text).ToArray();
        if (range is not ["İlk fıkra.\nİkinci fıkra.", "(1) Bentler aşağıdadır.\na) İlk koşul.\nb) Sonraki koşul.\n(2) İkinci fıkra."])
            throw new Exception("Expected native article boundaries and no adjacent captions or scripts.");
        var paragraph = UyapArticleSelection.SelectBody(content, nodes[0],
            ReadRequest("""{"lawNumber":"6098","articleFrom":"49","paragraph":2}"""), out _);
        if (paragraph is not { Text: "İkinci fıkra.", ParagraphBasis: "html-paragraph" })
            throw new Exception("Expected the second HTML paragraph.");
        var clause = UyapArticleSelection.SelectBody(content, nodes[1],
            ReadRequest("""{"lawNumber":"6098","articleFrom":"50","paragraph":1,"clause":"a"}"""), out _);
        if (clause is not { Text: "a) İlk koşul.", ParagraphBasis: "printed-number" })
            throw new Exception("Expected the first labeled clause in numbered paragraph 1.");
        var phraseRequest = ReadRequest("""{"lawNumber":"6098","documentText":"koşul"}""");
        var phrase = UyapArticleSelection.SelectBody(content, nodes[1], phraseRequest, out _);
        if (phrase is null || !phrase.Text.Contains("İlk koşul", StringComparison.Ordinal))
            throw new Exception("Expected locally found official phrase.");

        var incompleteContent = content with
        {
            Articles = new Dictionary<string, IReadOnlyList<UyapTextBlock>>
            {
                [nodes[0].Address] = [],
                [nodes[1].Address] = content.Articles[nodes[1].Address]
            }
        };
        var missing = nodes[0] with { Id = "99", Address = "madde 51" };
        var (partialHits, incomplete) = UyapArticleSelection.SelectFragments(incompleteContent,
            [nodes[0], nodes[1], missing], phraseRequest, Token);
        if (!incomplete || partialHits.Count != 1 || partialHits[0].Node != nodes[1])
            throw new Exception("An incomplete UYAP text should preserve verified hits and report incomplete coverage.");

        Expect("invalid-query", () => ReadRequest("""{"lawNumber":"6098","articleFrom":"49","articleTo":"66"}"""));
        Expect("invalid-query", () => ReadRequest("""{"lawNumber":"6098","paragraph":2}"""));
        Expect("identity-unverified", () => UyapStatuteTree.Read(Tree(), request with { LawNumber = "6100" }, Token));
        Expect("identity-unverified", () => UyapStatuteText.Read(Content(), request with { LawNumber = "6100" }, Token));
        Expect("source-changed", () => UyapStatuteText.Read("{{source-drift"u8.ToArray(), request, Token));
        Expect("article-index-unverified", () => UyapArticleSelection.SelectNodes(tree, request with { ArticleTo = "madde 51" }));
        Expect("article-index-unverified", () => UyapArticleSelection.SelectBody(content, nodes[1], request with { Paragraph = 77 }, out _));
        Expect("article-index-unverified", () => UyapArticleSelection.SelectBody(incompleteContent, nodes[0], request, out _));
        Expect("article-index-unverified", () => UyapArticleSelection.SelectBody(incompleteContent, missing, request, out _));
        Console.WriteLine("UYAP statute OK · verified law/tree · Gazette metadata · range, paragraph, clause and local phrase · malformed or wrong source rejected");
    }

    private static UyapStatuteRequest ReadRequest(string filters)
    {
        using var input = JsonDocument.Parse($$"""{"source":"uyap-mevzuat","query":"103273","filters":{{filters}}}""");
        var parsed = SearchRequest.Parse(input.RootElement);
        return UyapStatuteRequest.From(parsed.Query, parsed.Filters);
    }

    private static byte[] Tree() => JsonSerializer.SerializeToUtf8Bytes(new
    {
        metadata = new { FMTY = "SUCCESS" },
        data = new
        {
            mevzuatId = Document, maddeId = "1", parentMaddeId = "-1", title = Law, description = "SENTETİK KANUN",
            guncellemeTarihi = "2026-07-31T11:57:47.000+00:00", children = new object[]
            {
                new
                {
                    mevzuatId = Document, maddeId = "2", parentMaddeId = "1", maddeBaslik = "Bölüm A",
                    children = new object[]
                    {
                        new { mevzuatId = Document, maddeId = "3", parentMaddeId = "2", maddeNo = "49", children = Array.Empty<object>() },
                        new { mevzuatId = Document, maddeId = "4", parentMaddeId = "2", maddeNo = "50", children = Array.Empty<object>() }
                    }
                }
            }
        }
    });

    private static byte[] Content() => JsonSerializer.SerializeToUtf8Bytes(new
    {
        metadata = new { FMTY = "SUCCESS" },
        data = new
        {
            mimeType = "text/html", version = "5",
            content = Convert.ToBase64String(Encoding.UTF8.GetBytes("""
                <p>Kanun Numarası : 6098</p><p>Yayımlandığı Resmî Gazete : Tarih : 4/2/2011 Sayı : 27836</p>
                <p><b>MADDE 49-</b> İlk fıkra.</p><p>İkinci fıkra.</p>
                <p><b>C. Bölüm başlığı</b></p>
                <p><b>MADDE 50-</b> (1) Bentler aşağıdadır.</p><p>a) İlk koşul.</p><p>b) Sonraki koşul.</p>
                <p>(2) İkinci fıkra.</p><script>Madde 51: script sentineli</script>
                <p>12/1/2011 TARİHLİ ve 6098 SAYILI KANUNA İŞLENEMEYEN HÜKÜMLER</p>
                <p>MADDE 49- Bu satır ana metin değildir.</p>
                """))
        }
    });

    private static void Expect(string code, Action operation)
    {
        try
        {
            operation();
            throw new Exception("Expected rejection " + code);
        }
        catch (ResearchFailure error) when (error.Code == code)
        {
        }
    }
}
