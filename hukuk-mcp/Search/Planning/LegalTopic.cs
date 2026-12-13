using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class LegalTopic
{
    // Query phrases are discovery hints, never assertions about the applicable article.
    private static readonly (string[] Roots, string Phrase)[] Topics =
    [
        (["kira", "bedel"], "kira bedeli"), (["kira", "artis"], "kira bedeli"), (["tahliye", "taahhu"], "tahliye taahhüdü"),
        (["tahliye", "ihtiyac"], "gereksinim"), (["evlilik", "sarsil"], "evlilik birliği"),
        (["hukuka", "aykiri", "zarar"], "hukuka aykırı"), (["sosyal", "medya", "hakaret"], "sosyal medya hakaret"), (["hakaret"], "hakaret"),
        (["is", "fesh", "arabulucu"], "arabulucu"), (["ise", "iade", "itiraz"], "arabulucu"),
        (["gecerli", "sebep"], "geçerli sebep"), (["kidem", "tazminat"], "kıdem tazminatı"),
        (["fazla", "mesai"], "fazla çalışma"), (["yillik", "izin"], "yıllık ücretli izin"),
        (["ihbar", "sure"], "bildirim süresi"), (["haftalik", "calisma"], "çalışma süresi"),
        (["ayip", "mal"], "ayıplı mal"), (["ayip", "hizmet"], "ayıplı hizmet"),
        (["secimlik", "hakl"], "seçimlik haklar"), (["cayma", "hakk"], "cayma hakkı"),
        (["ticari", "reklam"], "ticari reklam"), (["hakem", "heyet"], "tüketici hakem heyeti"),
        (["dogrudan", "temin"], "doğrudan temin"), (["asiri", "dusuk"], "aşırı düşük teklif"),
        (["pazarlik", "usul"], "pazarlık usulü"), (["mucbir", "sebep"], "mücbir sebep"),
        (["vergi", "ziya"], "vergi ziyaı"), (["transfer", "fiyatlandir"], "transfer fiyatlandırması"),
        (["pismanlik", "islah"], "pişmanlık ve ıslah"), (["gecikme", "faiz"], "gecikme faizi"),
        (["muris", "muvazaa"], "muris muvazaası"), (["manevi", "tazminat"], "manevi tazminat"),
        (["haksiz", "rekabet"], "haksız rekabet"), (["trafik", "kaza"], "trafik kazası"),
        (["ortaklig", "gideril"], "ortaklığın giderilmesi"), (["velayet"], "velayet"),
        (["idari", "islem"], "idari işlem"), (["imar", "plan"], "imar planı"),
        (["disiplin", "ceza"], "disiplin cezası"), (["kamulastir"], "kamulaştırma"),
        (["ise", "iade"], "işe iade"), (["fazla", "calis"], "fazla çalışma"),
        (["ihale", "saydam"], "saydamlık"), (["itirazen", "sikayet"], "itirazen şikâyet"),
        (["idareye", "sikayet", "basvuru"], "idareye şikayet"),
        (["gayrimenkul", "sermaye"], "gayrimenkul sermaye iradı"),
        (["katma", "deger"], "katma değer vergisi"), (["kdv"], "katma değer vergisi")
    ];

    internal static bool PreserveWording(LegalQuestion question, bool keepPartyInPhrase = false)
    {
        foreach (var word in question.Terms)
        {
            if (keepPartyInPhrase && (word.StartsWith("isci", StringComparison.Ordinal) ||
                word.StartsWith("isveren", StringComparison.Ordinal))) continue;
            if (Qualifier().IsMatch(word)) return true;
            if (!word.Any(char.IsDigit)) continue;
            if (question.Law is not { } law || word != law.Number && law.Article != "madde " + word)
                return true;
        }
        return false;
    }

    internal static string? ForContent(LegalQuestion question, bool court = false)
    {
        if (!court && StatuteTerms.Termination(question) is { } termination) return termination;
        if (PreserveWording(question)) return null;

        if (court && question.Folded.Contains("ise iade")) return "işe iade";
        if (!court)
        {
            if (StatuteTerms.For(question) is { } provision) return provision;
            if (question.Law?.Number == "3065" && question.Folded.Contains("kdv indirim"))
                return "indirim";
            if (question.Folded.Contains("ayipli mal"))
            {
                if (question.Folded.Contains("secimlik hak")) return "seçimlik haklar";
                if (question.Folded.Contains("zamanasimi")) return "zamanaşımı";
            }
        }
        foreach (var (roots, phrase) in Topics)
            if (roots.All(root => question.Terms.Any(w => MatchesRoot(w, root))))
                return phrase;
        return null;
    }

    private static bool MatchesRoot(string word, string root) => root is "is" or "ise" or "kdv"
        ? word == root
        : word.StartsWith(root, StringComparison.Ordinal);

    [GeneratedRegex(@"\A(?:istisna|haric|degil|olma|aleyh|lehi|isci|isveren|disinda|kapsamayan|icermeyen|yok|redd|ret\b|uygulanma|tutulma|yasak|aksine|sadece|yalnizca)")]
    private static partial Regex Qualifier();

    internal static string TrimRequest(string text)
    {
        var result = PoliteEnding().Replace(text, "").Trim(' ', '.', '?', ',');
        return result.Length < 2 ? text : result;
    }

    [GeneratedRegex(@"\s+(?:bul|ara|aç|getir|göster|gösterir|getirir|bulur|araştır)(?:\s+m[ıiuü]s[ıiuü]n(?:[ıiuü]z)?)?[.?!]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PoliteEnding();
}
