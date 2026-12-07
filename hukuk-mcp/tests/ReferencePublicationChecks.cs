using System.Text;
using AcikDava.HukukMcp;

internal static class ReferencePublicationChecks
{
    internal static void CheckDownloadedFixture(string path, string source, string query)
    {
        var publication = Resolve(source, query, new());
        var bytes = File.ReadAllBytes(path);
        var parsed = ReferencePublicationReader.Read(source, publication, bytes, CancellationToken.None);
        Console.WriteLine(parsed.Title);
    }

    internal static void Run()
    {
        const string Ecfr = ReferencePublicationSources.Ecfr;
        var on = new SearchFilters(EffectiveOn: "2025-01-01");
        ReferencePublicationSearchClient.Validate(Ecfr, "1 1", 1, on);
        var ecfr = Resolve(Ecfr, "1 1", on);
        if (ecfr.Address.PathAndQuery != "/api/versioner/v1/full/2025-01-01/title-1.xml?part=1")
            throw new InvalidOperationException("eCFR snapshot URL mismatch.");
        Expect("invalid-query", () => ReferencePublicationSearchClient.Validate(Ecfr, "1 1", 1, new()));
        Expect("invalid-query", () => ReferencePublicationSearchClient.Validate(Ecfr, "1 1&part=2", 1, on));
        Expect("invalid-query", () => ReferencePublicationSearchClient.Validate(Ecfr, "1 1", 2, on));
        Expect("unsupported-filter", () => ReferencePublicationSearchClient.Validate(Ecfr, "1 1", 1, on with { Language = "ENG" }));

        const string cfrFixture = """
            <DIV5 TYPE="PART" N="1"><HEAD>PART 1—DEFINITIONS</HEAD><DIV8><P>Sample provision.</P></DIV8></DIV5>
            """;
        RequireText(Read(Ecfr, ecfr, cfrFixture), "Sample provision.");
        Expect("source-changed", () => Read(Ecfr, ecfr, cfrFixture.Replace("N=\"1\"", "N=\"2\"", StringComparison.Ordinal)));

        const string Canada = ReferencePublicationSources.Canada;
        var canada = Resolve(Canada, "A-1", new());
        const string act = "<Statute><Identification><ConsolidatedNumber>A-1</ConsolidatedNumber><ShortTitle>Sample Act</ShortTitle></Identification><Body><Section><Text>Sample Act text.</Text></Section></Body></Statute>";
        RequireText(Read(Canada, canada, act), "Sample Act text.");
        Expect("source-changed", () => Read(Canada, canada, act.Replace("A-1", "A-2", StringComparison.Ordinal)));
        Expect("invalid-query", () => ReferencePublicationSearchClient.Validate(Canada, "../A-1", 1, new()));

        const string Threshold = ReferencePublicationSources.ConsumerThreshold;
        var consumer = Resolve(Threshold, "2026", new());
        var threshold = $"<h1>{consumer.Title}</h1><p>186.000 Türk Lirasının altında bulunan uyuşmazlıklar.</p>";
        RequireText(Read(Threshold, consumer, threshold), "186.000");
        Expect("source-changed", () => Read(Threshold, consumer, threshold.Replace("186.000", "185.000", StringComparison.Ordinal)));
        Expect("source-changed", () => Read(Threshold, consumer, threshold.Replace("altında", "üzerinde", StringComparison.Ordinal)));

        const string Land = ReferencePublicationSources.LandRegistry;
        var land = Resolve(Land, "2025/8", new());
        var landPage = $"<div hidden><h1>{land.Title}</h1><span>{land.EvidenceMarker}</span><article><p>Örnek duyuru.</p><script>discard</script></article></div>";
        RequireText(Read(Land, land, landPage), "Örnek duyuru.");
        Expect("source-changed", () => Read(Land, land, landPage.Replace(land.EvidenceMarker, "21 Eylül 2026", StringComparison.Ordinal)));

        const string expected = "https://eur-lex.europa.eu/legal-content/EN/NIM/?uri=CELEX:32019L1937";
        if (ReferencePublicationSources.TranspositionBrowserAddress("32019l1937") != expected ||
            ReferencePublicationSources.TranspositionBrowserAddress("32019L1937&other=true") is not null ||
            ReferencePublicationSources.Supports(ReferencePublicationSources.EuTransposition))
            throw new InvalidOperationException("Unexpected EUR-Lex browser or network access.");
        Console.WriteLine("Reference publications OK · source identity · exact locators · date gates · threshold proof");
    }

    private static ReferencePublication Resolve(string source, string query, SearchFilters filters) =>
        ReferencePublicationSources.Resolve(source, query, filters) ?? throw new InvalidOperationException("Missing locator.");

    private static string Read(string source, ReferencePublication publication, string payload) =>
        ReferencePublicationReader.Read(source, publication, Encoding.UTF8.GetBytes(payload), CancellationToken.None).Text;

    private static void RequireText(string value, string expected)
    {
        if (!value.Contains(expected, StringComparison.Ordinal))
            throw new InvalidOperationException("Missing publication text.");
    }

    private static void Expect(string code, Action check)
    {
        try
        {
            check();
        }
        catch (ResearchFailure failure) when (failure.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"Expected {code}.");
    }
}
