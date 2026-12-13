using AcikDava.HukukMcp;

internal static class StatuteArticleChecks
{
    internal static void Run()
    {
        CheckPdfIdentity();
        CheckDatedAppendix();
        CheckMainLawAppendix();
        CheckLongArticleLocations();
        CheckCaptionSearch();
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

    private static void CheckCaptionSearch()
    {
        const string statute = "Madde 1- Bozma sebepleri saklıdır.\nMadde 2- Başka hüküm.\n" +
            "Bozma sebepleri:12\n[Sayfa 2]\nMadde 3- Mahkeme kararı bozar.";
        var hits = StatuteArticleExtractor.FindContaining(statute, "bozma sebepleri", false);
        if (hits is not [{ Address: "madde 3", CaptionMatch: true }, { Address: "madde 1", CaptionMatch: false }] ||
            hits[0].TextSha256 != StatuteArticleExtractor.Find(statute, "madde 3", false)?.TextSha256)
            throw new Exception("The caption was assigned to the previous article or changed the body hash.");
        ExpectUnverified(() => StatuteArticleExtractor.FindContaining(
            "Kapsam\nMadde 9- A.\nMadde 9- B.", "kapsam", false));
    }

    private static void CheckLongArticleLocations()
    {
        var longBody = "Madde 53- " + new string('a', 20_001) + " itirazen şikâyet.";
        var statute = "[Sayfa 1]\r\n" + longBody + "\r\n[Sayfa 2]\r\nMadde 54- İtirazen şikâyet.";
        var results = StatuteArticleExtractor.FindContaining(statute, "itirazen şikâyet", false);
        var hash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(longBody)));
        if (results is not [{ Address: "madde 53", EndPage: 1 }, { Address: "madde 54", StartPage: 2 }] ||
            results[0].TextSha256 != hash || System.Text.Json.JsonSerializer.Serialize(results).Contains("aaaa"))
            throw new Exception("A long article hid another result or exposed its body.");
        ExpectUnverified(() => StatuteArticleExtractor.FindContaining(statute, "itirazen şikâyet", true));
        try { StatuteArticleExtractor.Find(statute, "madde 53", false); }
        catch (ResearchFailure failure) when (failure.Code == "too-large") { return; }
        throw new Exception("A long article bypassed the direct-read limit.");
    }

    private static void CheckMainLawAppendix()
    {
        const string statute = """
            Madde 29 – İndirim konusu.
            Geçici Madde 2 – Ana hüküm.
            Madde 63 – Yürütme.
            25/10/1984 TARİHLİ VE 3065 SAYILI ANA KANUNA
            İŞLENEMEYEN HÜKÜMLER:
            2 – Başka kanunun geçici maddeleri:
            Geçici Madde 2 – İndirim hakkında başka hüküm.
            """;
        if (StatuteArticleExtractor.FindContaining(statute, "indirim", false) is not [{ Address: "madde 29" }] ||
            StatuteArticleExtractor.Find(statute, "geçici madde 2", false)?.Text != "Geçici Madde 2 – Ana hüküm." ||
            StatuteArticleExtractor.Find(statute, "madde 63", false) is not { Boundary: "appendix", Text: "Madde 63 – Yürütme." })
            throw new Exception("Provisions from a separate law crossed the main law appendix boundary.");
    }

    private static void CheckDatedAppendix()
    {
        const string statute = """
            Madde 20- Ana hüküm.
            Madde 21- Pazarlık usulü ile alım.
            [Sayfa 72]
            4/1/2002 TARİHLİ VE 4734 SAYILI KANUNA İŞLENEMEYEN HÜKÜMLER
            1) 12/6/2002 tarihli ve 4761 sayılı Kanunun hükmüdür:
            Madde 20- Pazarlık usulü başka kanunda.
            """;
        if (StatuteArticleExtractor.Find(statute, "madde 20", false)?.Text != "Madde 20- Ana hüküm." ||
            StatuteArticleExtractor.FindContaining(statute, "pazarlık usulü", false) is not
                [{ Address: "madde 21", Boundary: "appendix", EndPage: 1 }])
            throw new Exception("An amendment in a dated appendix leaked into the law.");
        ExpectUnverified(() => StatuteArticleExtractor.FindContaining(
            "Madde 20- Ana hüküm.\nMadde 20- Başka hüküm.", "hüküm", false));
    }

    private static void CheckPdfIdentity()
    {
        foreach (var label in new[] { "Kanun Numarası", "Kanunun Numarası", "KANUN NUMARASI" })
            StatutePdfEvidence.VerifyIdentity($"ÖRNEK KANUN\r\n{label}  : 4734\r\nKabul Tarihi", "4734");
        foreach (var heading in new[]
        {
            "Kanunun Numarası : 4735", "Kanun Numarası : 47340", "Kanun Numarası : 4734/1",
            "Önceki Kanun Numarası : 4734", "Kanun Numarası : 4734\nKanun Numarası : 4735",
            "Kanun Numarası :\n4734", new string('A', 1600) + "\nKanun Numarası : 4734"
        })
        {
            try { StatutePdfEvidence.VerifyIdentity(heading, "4734"); }
            catch (ResearchFailure error) when (error.Code == "identity-unverified") { continue; }
            throw new Exception("Ambiguous or incorrect law header was accepted.");
        }
        foreach (var (number, series) in new[] { ("193", 4), ("213", 4), ("4734", 5), ("6098", 5) })
            if (OfficialLegislationClient.DefaultPdfAddress(number) !=
                $"https://www.mevzuat.gov.tr/MevzuatMetin/1.{series}.{number}.pdf")
                throw new Exception("Incorrect statute PDF series.");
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
