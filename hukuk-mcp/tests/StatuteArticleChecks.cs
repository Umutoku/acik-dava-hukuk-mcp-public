using AcikDava.HukukMcp;

internal static class StatuteArticleChecks
{
    internal static void Run()
    {
        const string statute = """
            [Sayfa 1]
            MADDE 49- Örnek ana metin.
            [Sayfa 2]
            İkinci sayfadaki devamı.
            [Sayfa 3]
            B. Sorumluluk
            I. Zararın ispatı
            MADDE 50 – Başka madde.
            Geçici Madde 49 — Örnek geçici metin.
            6098 SAYILI KANUNA İŞLENEMEYEN HÜKÜMLER
            MADDE 49- Bu başka bir kanunun ekindeki metindir.
            """;

        var main = StatuteArticleExtractor.Find(statute.Replace("\n", "\r\n"), "madde 49", partial: false);
        var temporary = StatuteArticleExtractor.Find(statute, "geçici madde 49", partial: false);
        if (main is not { StartPage: 1, EndPage: 2, Boundary: "next-article-heading" } ||
            !main.Text.Contains("İkinci sayfadaki devamı.") || main.Text.Contains("Sayfa") ||
            main.Text.Contains("Başka madde.") || main.Text.Contains("Sorumluluk") || temporary is not { Boundary: "appendix" } ||
            temporary.Text.Contains("başka bir kanunun"))
        {
            throw new Exception("Statute article scope is wrong.");
        }

        if (StatuteArticleExtractor.Find(statute, "madde 51", partial: false) is not null)
            throw new Exception("Missing article should have an empty result.");
        ExpectUnverified(() => StatuteArticleExtractor.Find("MADDE 49- Kesilmiş metin.", "madde 49", partial: true));
        ExpectUnverified(() => StatuteArticleExtractor.Find("MADDE 49- A\nMADDE 49- B", "madde 49", partial: false));
        if (LawQuery.Parse("6098 geçici madde 2") is not { Number: "6098", Article: "geçici madde 2" } ||
            LawQuery.Parse("Türk Borçlar Kanunu") is not { Title: "Türk Borçlar Kanunu" })
        {
            throw new Exception("Law query variants were not preserved.");
        }

        Console.WriteLine("Article OK · exact address · temporary article · page range · appendix · incomplete/duplicate handling");
    }

    private static void ExpectUnverified(Action action)
    {
        try
        {
            action();
        }
        catch (ResearchFailure error) when (error.Code == "article-index-unverified")
        {
            return;
        }

        throw new Exception("Unverified article was accepted.");
    }
}
