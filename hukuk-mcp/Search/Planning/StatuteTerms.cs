namespace AcikDava.HukukMcp;

// Use searchable statutory language. Only the source PDF supplies article addresses.
internal static class StatuteTerms
{
    internal static string? Termination(LegalQuestion question)
    {
        var text = question.Folded;
        if (!text.Contains("fesih") || !(text.Contains("derhal") || text.Contains("bildirimsiz")) ||
            LegalTopic.PreserveWording(question, keepPartyInPhrase: true)) return null;
        var worker = question.Has("isci", "iscinin");
        var employer = question.Has("isveren", "isverenin");
        if (worker == employer) return null;
        return worker ? "işçinin haklı nedenle derhal fesih" : "işverenin haklı nedenle derhal fesih";
    }

    internal static string? For(LegalQuestion question)
    {
        var text = question.Folded;
        bool Has(string fragment) => text.Contains(fragment, StringComparison.Ordinal);
        if (Has("kira") && Has("yenile") && Has("artis")) return "yenilenen kira dönemleri";
        if (Has("tahliye") && Has("taahhu") && Has("kiraci")) return "boşaltmayı yazılı";
        if (Has("cevap dilekc") && Has("sure")) return "cevap dilekçesini verme süresi";
        if (Has("bozma") && Has("sebep")) return "bozma sebepleri";
        if (Has("ilgili kisi") && Has("haklar")) return "ilgili kişinin hakları";
        if (Has("ihale") && Has("rekabet") && Has("saydam")) return "temel ilkeler";
        if (Has("tarh") && Has("zamanasim")) return "zamanaşımı süreleri";
        if (Has("kacakcilik") && Has("suc")) return "kaçakçılık suçları";
        if (question.Law is null && question.Has("kdv") && Has("indirim")) return "vergi indirimi";
        if (Has("ihbar") && Has("sure") && Has("is kanunu")) return "süreli fesih";
        if (Has("ise iade") && Has("gecerli seb")) return "feshin geçerli sebebe";
        if (Has("gecersiz") && Has("fesh") && Has("sonuc")) return "feshin sonuçları";
        if (Has("ispat") && Has("yuk") && Has("ayip")) return "ispat yükü";
        if (Has("cayma") && (Has("internet") || Has("mesafeli"))) return "mesafeli sözleşme";
        if (Has("tuketici") && Has("hakem heyet") && Has("basvuru")) return "tüketici hakem heyetlerine başvuru";
        return null;
    }
}
