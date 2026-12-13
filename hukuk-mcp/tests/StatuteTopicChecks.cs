using System.Text.Json;
using AcikDava.HukukMcp;

internal static class StatuteTopicChecks
{
    internal static void Run()
    {
        const string sample = """
            [Sayfa 1]
            Madde 1- Kayıtlar okunur.
            A. Ürün değişimi
            I. Genel kural
            Madde 2- Başvuru yazılı yapılır.
            Madde 3- Ürün teslim tarihinden itibaren sayılır.
            999 SAYILI KANUNA İŞLENEMEYEN HÜKÜMLER
            Madde 4- Ürün değişimi burada yer alır.
            """;
        var hits = StatuteArticleExtractor.FindContaining(sample, "Ürün değişiminin genel kuralı nedir?", false, true);
        if (hits.FirstOrDefault() is not { Address: "madde 2", CaptionMatch: true } ||
            hits.Any(h => h.Address is "madde 1" or "madde 4") ||
            hits[0].TextSha256 != StatuteArticleExtractor.Find(sample, "madde 2", false)?.TextSha256)
            throw new Exception("Topic locations must preserve the article boundary and body digest.");
        if (StatuteArticleExtractor.FindContaining(sample, "yasal dayanağı nedir?", false, true).Count > 0 ||
            StatuteArticleExtractor.FindContaining(sample, "Ürün değişiminin genel kuralı nedir?", false).Count > 0)
            throw new Exception("Generic or literal query generated unrelated topic candidates.");
        var many = string.Join("\n", Enumerable.Range(1, 14).Select(i => $"Madde {i}- Fatura ödemesi."));
        if (StatuteArticleExtractor.FindContaining(many, "fatura ödemesi", false, true).Count != 10)
            throw new Exception("Topic result bound failed.");
        foreach (var (text, partial) in new[] { (many, true), (many + "\nMadde 1- Fatura ödemesi.", false) })
        {
            try { StatuteArticleExtractor.FindContaining(text, "fatura ödemesi", partial, true); }
            catch (ResearchFailure failure) when (failure.Code == "article-index-unverified") { continue; }
            throw new Exception("An uncertain topic location was returned.");
        }
        foreach (var filters in new[] {
            new { searchIn = "topic", lawNumber = (string?)null, legislationType = "kanun" },
            new { searchIn = "topic", lawNumber = (string?)"6098", legislationType = "teblig" }
        })
        {
            try { SearchRequest.Parse(JsonSerializer.SerializeToElement(new {source="kanun", query="kira", filters})); }
            catch (ResearchFailure) { continue; }
            throw new Exception("An unscoped topic request was accepted.");
        }
        Console.WriteLine("Topic OK · heading hierarchy · unchanged hash · scope · negative · limit · ambiguous index");
    }
}
