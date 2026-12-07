namespace AcikDava.HukukMcp;

internal sealed record CloutInstrument(string Code, string Scope, Uri Address)
{
    internal static readonly CloutInstrument Cisg = Create("CISG");
    private static readonly CloutInstrument[] Instruments =
    [
        Cisg,
        Create("NYC"),
        Create("MAL"),
        Create("MLCBI"),
        Create("MLEC"),
        Create("MLES"),
        Create("LC", "clout-abstracts-limitation-convention"),
        Create("HR", "clout-abstracts-hamburg-rules"),
        Create("MLICT"),
        Create("ECC"),
        Create("MLETR"),
        Create("MML", "MMLCLOUTabstracts"),
        Create(CloutGuaranteeIndex.Code, CloutGuaranteeIndex.Page)
    ];

    internal static CloutInstrument? Find(string code) => Array.Find(Instruments, instrument => instrument.Code == code);

    private static CloutInstrument Create(string code, string? page = null)
    {
        var key = code.ToLowerInvariant();
        return new(code, $"official-uncitral-clout-{key}-index",
            new($"https://{OfficialBudgetHosts.Uncitral}/en/{page ?? "clout-abstracts-" + key}"));
    }
}
