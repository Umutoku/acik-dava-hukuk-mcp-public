namespace AcikDava.HukukMcp;

internal sealed record LegislationCategory(string FormType, string FormSubtype, int[] ResponseTypes)
{
    internal const string Decree = "cumhurbaskanligi-kararnamesi";
    internal const string DecreeLaw = "kanun-hukmunde-kararname";
    internal const string RepealedLaw = "mulga-kanun";
    internal const string DecreeForm = "CumhurbaskaniKararnameleri";
    internal const string DecreeLawForm = "KHK";
    internal const string RepealedForm = "MulgaKanun";
    private const string DefaultSubtype = "OsmanliKanunu";

    internal static LegislationCategory? Find(string key) => key switch
    {
        "kanun" => new("Kanun", "OsmanliKanunu", [1]),
        "yonetmelik" => new("TumYonetmelik", "TumYonetmelik", [7, 8, 10, 21]),
        "kurum-yonetmeligi" => new("TumYonetmelik", "7", [7]),
        "universite-yonetmeligi" => new("TumYonetmelik", "8", [8]),
        "bakanlar-kurulu-yonetmeligi" => new("TumYonetmelik", "10", [10]),
        "cumhurbaskanligi-yonetmeligi" => new("TumYonetmelik", "21", [21]),
        "teblig" => new("Teblig", "OsmanliKanunu", [9]),
        "tuzuk" => new("Tuzuk", "OsmanliKanunu", [2]),
        Decree => new(DecreeForm, DefaultSubtype, [19]),
        DecreeLaw => new(DecreeLawForm, DefaultSubtype, [4]),
        RepealedLaw => new(RepealedForm, "1", [5]),
        _ => null
    };

    internal static string DocumentType(int type) => type switch
    {
        1 => "kanun",
        2 => "tuzuk",
        4 => DecreeLaw,
        5 => RepealedLaw,
        7 => "kurum-yonetmeligi",
        8 => "universite-yonetmeligi",
        9 => "teblig",
        10 => "bakanlar-kurulu-yonetmeligi",
        19 => Decree,
        21 => "cumhurbaskanligi-yonetmeligi",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
