using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class LegalQuestion
{
    internal string Text { get; }
    internal string Folded { get; }
    internal HashSet<string> Terms { get; }
    internal StatuteMention? Law { get; }
    internal bool AmbiguousLaw { get; }

    internal LegalQuestion(string text)
    {
        Text = text;
        Folded = SearchText.FoldTurkish(text);
        Terms = Words().Matches(Folded).Select(m => m.Value).ToHashSet(StringComparer.Ordinal);
        PublisherWording.AddNames(Folded, Terms);
        foreach (Match match in Inflected().Matches(Folded))
            Terms.Add(match.Groups[1].Value);
        Law = StatuteMention.Parse(Folded, out var ambiguous);
        AmbiguousLaw = ambiguous;
    }

    internal bool Has(params string[] words) => Terms.Overlaps(words);
    internal bool MentionsCourt => Has("aym", "yargitay", "danistay", "sayistay", "emsal", "ictihat") ||
        Folded.Contains("uyusmazlik mahkeme", StringComparison.Ordinal);

    internal bool AsksForLaw => AmbiguousLaw || Law is not null || Has("madde", "maddeyi", "maddeden", "mevzuat", "kanun", "yonetmelik", "teblig",
        "hukum", "hukmu", "hukmunu", "hukmunun", "hukumleri", "kanuni", "yasal", "dayanak", "dayanagi", "dayanagini") ||
        Folded.Contains("nerede duzenlen", StringComparison.Ordinal) ||
        Folded.Contains("nerede yaz", StringComparison.Ordinal);

    // Expand legal nouns only. Stemming every term would conflate unrelated names and topics.
    [GeneratedRegex(@"\b(madde|kanun|yonetmelik|teblig|mevzuat|ihale|tutanak|gazete|ictihat|emsal|bulten|sirkuler|ozelge|teklif|gerekce|komisyon|daire|hukum|dayanak)(?:ler|lar)?(?:i|u|a|e|ye|ya|ini|unu|in|un|si|su|nin|nun|sinin|sini|de|da|te|ta|den|dan|ten|tan|nde|nda|inde|inda|unda|daki|deki|taki|teki|undaki|indeki|sinde|siyle|sindeki|yle|yla)\b")]
    private static partial Regex Inflected();

    [GeneratedRegex(@"[\p{L}\d]+")]
    private static partial Regex Words();
}
