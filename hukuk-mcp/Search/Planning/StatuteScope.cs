namespace AcikDava.HukukMcp;

// Narrow a topic to one primary text only when the question gives a matching domain.
// Never infer an article number or replace the user's explicit law.
internal static class StatuteScope
{
    internal static string? Suggest(LegalQuestion question, string phrase)
    {
        if (question.Law is not null || question.AmbiguousLaw ||
            LegalTopic.PreserveWording(question) && StatuteTerms.Termination(question) != phrase)
            return null;
        var text = question.Folded;
        if (text.Contains("degisiklik") || text.Contains("degistiren") || text.Contains("tum kanun") ||
            text.Contains("butun kanun") || text.Contains("birden fazla"))
            return null;

        return phrase switch
        {
            "yenilenen kira dönemleri" or "boşaltmayı yazılı" => "6098",
            "gereksinim" when text.Contains("ev sahibi") || text.Contains("kiraya veren") || text.Contains("kiraci") => "6098",
            "evlilik birliği" when text.Contains("bosan") || text.Contains("sarsil") => "4721",
            "temel ilkeler" when text.Contains("ihale") => "4734",
            "doğrudan temin" => "4734",
            "mücbir sebep" when text.Contains("kamu ihale sozlesme") => "4735",
            "pişmanlık ve ıslah" or "gecikme faizi" when text.Contains("vergi") && !text.Contains("gumruk") => "213",
            "vergi indirimi" when question.Has("kdv") => "3065",
            "transfer fiyatlandırması" when text.Contains("ortulu kazanc") => "5520",
            "süreli fesih" when text.Contains("is kanunu") => "4857",
            "feshin geçerli sebebe" => "4857",
            "işçinin haklı nedenle derhal fesih" or "işverenin haklı nedenle derhal fesih" => "4857",
            "yıllık ücretli izin" when text.Contains("kidem") => "4857",
            "ayıplı mal" or "ayıplı hizmet" or "mesafeli sözleşme" or "tüketici hakem heyetlerine başvuru" => "6502",
            "ispat yükü" when text.Contains("tuketici") => "6502",
            "kira bedeli" when text.Contains("konut") || text.Contains("catili isyeri") => "6098",
            "pazarlık usulü" when text.Contains("ihale") => "4734",
            "aşırı düşük teklif" or "itirazen şikâyet" => "4734",
            "arabulucu" when text.Contains("is sozlesme") || text.Contains("ise iade") => "4857",
            "çalışma süresi" when text.Contains("haftalik") && text.Contains("normal") => "4857",
            "yıllık ücretli izin" or "fazla çalışma" when text.Contains("is kanunu") => "4857",
            "seçimlik haklar" when text.Contains("tuketici") => "6502",
            "gayrimenkul sermaye iradı" when text.Contains("gelir vergisi") => "193",
            _ => null
        };
    }
}
