using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

// Rank within one verified PDF. No article numbers, query logs or external model.
internal sealed partial class StatuteTopic
{
    internal const string Mode = "topic";
    private const int CandidateLimit = 10;
    private static readonly HashSet<string> Ignore = new(StringComparer.Ordinal)
    {
        "kanun", "madde", "sayil", "hukum", "hukmu", "hukme", "hangi", "duzen", "goste", "bulun",
        "getir", "nedir", "neler", "nered", "nerey", "nasil", "dayan", "ilisk", "ilgil", "yapil",
        "kapsa", "konus", "bir", "icin", "gore", "olan", "olara", "miyim", "misin", "acaba",
        "bakma", "bakim", "ariyo", "veril", "sayan", "geciy", "mevzu", "veren", "halin", "hali", "taleb",
        "tck", "tbk", "tmk", "hmk", "vuk", "gvk", "kdv", "kvk", "tkhk", "kdvk", "karsi", "yaziy",
        "metni", "metin", "tamam", "gunce", "tam", "pdf", "ara", "bul", "acar"
    };

    private static readonly Dictionary<string, string> Synonyms = new()
    {
        ["depoz"] = "guven", ["kiral"] = "kira", ["kirac"] = "kira",
        ["gucle"] = "guclu", ["gunun"] = "zaman", ["kosul"] = "sart",
        ["sartl"] = "sart", ["tarif"] = "tanim", ["maksa"] = "amac", ["amaci"] = "amac",
        ["sekli"] = "sekil", ["sekle"] = "sekil"
    };

    private readonly HashSet<string> terms;
    private sealed record Hit(int Index, HashSet<string> Caption, int TitleSize, HashSet<string> Lead, HashSet<string> Body);
    private readonly List<Hit> hits = [];
    private readonly Dictionary<string, int> frequencies = [];
    private int articleCount;

    internal StatuteTopic(string query)
    {
        var text = SearchText.FoldTurkish(query);
        terms = Words(text).Where(t => !Ignore.Contains(t)).ToHashSet();
        if (text.Contains("kac kez") || text.Contains("kac defa")) terms.Add("sayis");
        if (text.Contains("nasil bir") || text.Contains("ne demek")) terms.Add("tanim");
        if (text.Contains("sekil serbest")) terms.UnionWith(["genel", "kural"]);
        if (text.Contains("basit hal") || text.Contains("temel tanim") || text.Contains("temel sekl"))
            terms.ExceptWith(["nitel", "halle", "tanim", "temel", "sucun", "basit"]);
    }
    internal static bool HasTerms(string query) => new StatuteTopic(query).terms.Any(IsSubstantive);

    private static bool IsSubstantive(string term) => term is not ("yasal" or "genel" or "kural" or "tanim" or "temel");

    [GeneratedRegex("[a-z]{3,}")]
    private static partial Regex Token();

    private static IEnumerable<string> Words(string text)
    {
        foreach (Match word in Token().Matches(SearchText.FoldTurkish(text)))
        {
            var value = word.Value;
            var root = value[..Math.Min(5, value.Length)];
            yield return Synonyms.GetValueOrDefault(root, root);
        }
    }

    private HashSet<string> Overlap(string text) => Words(text).Where(terms.Contains).ToHashSet();

    internal void Add(int index, string caption, string body)
    {
        articleCount++;
        var titleWords = Words(caption).ToHashSet();
        var title = titleWords.Where(terms.Contains).ToHashSet();
        var all = Overlap(body);
        all.UnionWith(title);
        if (all.Count == 0) return;
        foreach (var term in all) frequencies[term] = frequencies.GetValueOrDefault(term) + 1;
        hits.Add(new(index, title, titleWords.Count, Overlap(body[..Math.Min(300, body.Length)]), all));
    }

    internal IEnumerable<(int Index, bool Caption)> Best()
    {
        double Weight(string term) => Math.Log((articleCount + 1d) / (frequencies[term] + 1d)) + 1;
        double Score(Hit h)
        {
            var precision = (double)h.Caption.Count / Math.Max(1, h.TitleSize);
            var score = (3 + 4 * precision) * h.Caption.Sum(Weight) + h.Lead.Sum(Weight) + h.Body.Sum(Weight);
            return score * Math.Pow(h.Body.Count, 0.35);
        }
        return hits.Where(h => h.Body.Any(IsSubstantive) &&
                (h.Caption.Count > 0 || h.Body.Count >= Math.Min(2, terms.Count)))
            .OrderByDescending(Score)
            .ThenBy(h => h.Index)
            .Take(CandidateLimit)
            .Select(h => (h.Index, h.Caption.Count > 0));
    }
}
