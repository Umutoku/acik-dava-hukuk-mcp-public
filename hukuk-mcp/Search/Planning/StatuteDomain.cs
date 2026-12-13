namespace AcikDava.HukukMcp;

// Select a primary text, never an article. Explicit citations and multi-law questions
// are handled before these hints. The chosen scope stays visible in the preview.
internal static class StatuteDomain
{
    private static readonly (string Number, string[] Names, string[] Topics)[] Domains =
    [
        ("6098", ["borclar kanun"], ["depozito", "asiri yararlan", "zenginles", "asiri ifa", "haksiz fiil",
            "kiralanan", "kefalet", "kira sozlesme", "vekalet sozlesme", "genel islem kosul"]),
        ("6100", ["hukuk muhakemeleri kanun"], ["hukuk yargila", "ihtiyati tedbir", "belirsiz alacak",
            "dava sart", "yetki sozlesme", "kesin delil", "taleple bagli", "dava dilekce"]),
        ("4721", ["medeni kanun"], ["nisanlan", "bosan", "mal rejim", "miras", "erginlik", "soybag",
            "aile konut", "evlat edin", "velayet", "vesayet", "tapu sicil"]),
        ("5237", ["ceza kanun"], ["mesru savun", "suca tesebbus", "konut dokunulmaz", "dolandiric",
            "hirsizlik", "kasten yarala", "haksiz tahrik", "bilincli taksir", "zimmet suc"]),
        ("4857", ["is kanun"], ["is iliski", "is sozlesme", "is arama iz", "sut iz", "analik iz",
            "ara dinlenme", "hafta tatil", "calismaktan kacin", "kismi sureli calis", "fazla mesai"]),
        ("6502", ["tuketici kanun", "tuketicinin korunmasi hakkinda kanun"], ["tuketici", "paket tur",
            "on odemeli konut", "garanti belge", "mesafeli sozlesme", "ayipli hizmet", "konut finansman"]),
        ("4734", ["kamu ihale kanun"], ["ihale", "yaklasik maliyet"]),
        ("4735", ["kamu ihale sozlesmeleri kanun"], ["kamu ihale sozlesme"]),
        ("213", ["vergi usul kanun"], ["vergi hata", "vergi defter", "verginin re'sen", "verginin re’sen", "vergi incele",
            "vergi sorumlu", "vergi ziyai", "resen tarh", "vergi tarh"]),
        ("6698", ["kisisel verilerin korunmasi kanun"], ["kisisel veri", "veri sorumlu", "aydinlatma yukumlulugu"]),
        ("193", ["gelir vergisi kanun"], ["gelir vergisi", "serbest meslek kazanc"]),
        ("3065", ["katma deger vergisi kanun"], ["katma deger vergisi", "kdv"]),
        ("5520", ["kurumlar vergisi kanun"], ["kurumlar vergisi", "ortulu sermaye"])
    ];

    internal static string? Suggest(LegalQuestion question)
    {
        var text = " " + question.Folded;
        bool Contains(string prefix) => text.Contains(" " + prefix, StringComparison.Ordinal);
        var named = Domains.Where(d => d.Names.Any(Contains)).ToArray();
        if (named.Length > 0) return named.Length == 1 ? named[0].Number : null;
        var topics = Domains.Where(d => d.Topics.Any(Contains))
            .Where(d => d.Number != "4734" || !Contains("kamu ihale sozlesme")).ToArray();
        return topics.Length == 1 ? topics[0].Number : null;
    }

    internal static bool NeedsContext(LegalQuestion question, string phrase) => phrase switch
    {
        "manevi tazminat" => question.Folded.Contains("kisilik hakk") || question.Folded.Contains("bosan"),
        "ayıplı hizmet" => question.Folded.Contains("secimlik"),
        _ => false
    };

    internal static bool AllowsTopic(LegalQuestion question)
    {
        var text = question.Folded;
        return question.Law?.Article is null && !question.AmbiguousLaw && !question.MentionsCourt &&
            !question.Has("yonetmelik", "teblig", "tbmm", "sirkuler", "ozelge", "yururlukteki", "surum", "ikn", "ekap") &&
            !text.Contains("tum kanun") && !text.Contains("butun kanun") && !text.Contains("birden fazla") &&
            !text.Contains("degisiklik") && !text.Contains("degistiren") &&
            !question.Terms.Any(t => t.Any(char.IsDigit) && t != question.Law?.Number) &&
            !question.Has("bilmiyorum", "aleyhine", "lehine", "haric", "degil", "olmayan", "disinda");
    }
}
