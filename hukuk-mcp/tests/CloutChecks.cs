using System.Text;
using AcikDava.HukukMcp;

internal static class CloutChecks
{
    private const string Index = """
        <link rel="canonical" href="https://uncitral.un.org/en/clout-abstracts-cisg">
        <article><table>
        <tr><td>CLOUT number</td><td>Case title</td><td>Articles</td><td>Jurisdiction</td></tr>
        <tr><td><a href="https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/26">281</a></td>
        <td>Oberlandesgericht Koblenz; 2 U 1230/91</td><td>1(1); 39</td><td>Germany</td></tr>
        </table></article>
        """;

    internal static void Run()
    {
        var observed = new DateTimeOffset(2026, 11, 30, 8, 0, 0, TimeSpan.Zero);
        var parsed = Read(Index, "281") ?? throw new Exception("Expected CLOUT case.");
        if (parsed.EsasNo.Length != 0 || parsed.DecisionDate.Length != 0 || parsed.Text.Length != 0 ||
            parsed.KararNo != "281" || parsed.Details?.GetValueOrDefault("abstractIssue") != "26" ||
            parsed.Details?.GetValueOrDefault("jurisdiction") != "Germany" ||
            parsed.Details?.GetValueOrDefault("articles") != "1(1); 39" ||
            !parsed.Url.Equals("https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/26", StringComparison.Ordinal))
            throw new Exception("CLOUT case/issue metadata drift.");
        if (Read(Index, "282") is not null)
            throw new Exception("CLOUT false match against another case number.");
        var wrapped = Read(Index.Replace("Koblenz; 2", "Koblenz;<br>2", StringComparison.Ordinal), "281");
        if (wrapped?.Title != parsed.Title)
            throw new Exception("CLOUT titles must preserve whitespace across source lines.");
        Failure("source-changed", () => Read(Index.Replace("docs.un.org", "example.invalid", StringComparison.Ordinal), "281"));
        Failure("source-changed", () => Read(Index.Replace("clout-abstracts-cisg", "clout-abstracts-nyc", StringComparison.Ordinal), "281"));
        var mal = CloutInstrument.Find("MAL") ?? throw new Exception("Missing MAL chart.");
        var malIndex = Index.Replace("clout-abstracts-cisg", "clout-abstracts-mal", StringComparison.Ordinal);
        var arbitration = Read(malIndex, "281", mal) ?? throw new Exception("Expected MAL case.");
        if (arbitration.Id != parsed.Id || arbitration.Details?.GetValueOrDefault("instrument") != "MAL" ||
            arbitration.Details?.GetValueOrDefault("proof") != mal.Scope ||
            arbitration.Details?.GetValueOrDefault("indexUrl") != mal.Address.AbsoluteUri)
            throw new Exception("CLOUT instrument chart must preserve the case identity and supply selected publisher evidence.");
        var hybridIndex = malIndex.Replace("/A/CN.9/SER.C/ABSTRACTS/26", "/ A/CN.9/SER.C/ABSTRACTS/HYB/281", StringComparison.Ordinal);
        var hybrid = Read(hybridIndex, "281", mal) ?? throw new Exception("Expected hybrid case.");
        if (hybrid.Url != "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/HYB/281" ||
            hybrid.Details?.GetValueOrDefault("abstractSymbol") != "A/CN.9/SER.C/ABSTRACTS/HYB/281" ||
            hybrid.Details?.GetValueOrDefault("publicationSeries") != "HYB" || hybrid.Details.ContainsKey("abstractIssue"))
            throw new Exception("CLOUT must distinguish a standalone case abstract from a grouped publication issue.");
        var standalone = Read(hybridIndex.Replace("/HYB/281", "/MAL/281", StringComparison.Ordinal), "281", mal);
        if (standalone?.Details?.GetValueOrDefault("publicationSeries") != "MAL")
            throw new Exception("CLOUT standalone abstract must match its instrument and case number.");
        Failure("source-changed", () => Read(hybridIndex.Replace("/HYB/281", "/MAL/282", StringComparison.Ordinal), "281", mal));
        Failure("source-changed", () => Read(hybridIndex.Replace("/HYB/281", "/MLCBI/281", StringComparison.Ordinal), "281", mal));
        Failure("source-changed", () => Read(Index, "281", mal));
        Failure("invalid-query", () => CloutSearchClient.Validate(CloutSearchClient.Source, "0", 1, new()));
        Failure("invalid-query", () => CloutSearchClient.Validate(CloutSearchClient.Source, "https://example.org:281", 1, new()));
        Failure("invalid-query", () => CloutSearchClient.Validate(CloutSearchClient.Source, "UNKNOWN:281", 1, new()));
        Failure("unsupported-filter", () => CloutSearchClient.Validate(CloutSearchClient.Source, "281", 2, new()));
        Failure("invalid-query", () => CloutSearchClient.Validate(CloutSearchClient.Source, "LGIL:0", 1, new()));
        foreach (var code in new[] { "CISG", "NYC", "MAL", "MLCBI", "MLEC", "MLES", "LC", "HR", "MLICT", "ECC", "MLETR", "MML", "CIGSLC" })
            CloutSearchClient.Validate(CloutSearchClient.Source, code + ":281", 1, new());
        CheckGuarantees(observed);
        CheckLegislativeGuide(observed);
        Console.WriteLine("CLOUT OK · instrument-specific publisher charts · stable case identity · missing date stays absent · external link rejected");

        SearchDocument? Read(string html, string number, CloutInstrument? instrument = null) =>
            CloutInstrumentIndex.Read(Encoding.UTF8.GetBytes(html), instrument ?? CloutInstrument.Cisg, number, observed);
    }

    private static void CheckGuarantees(DateTimeOffset observed)
    {
        var instrument = CloutInstrument.Find(CloutGuaranteeIndex.Code) ?? throw new Exception("Missing CIGSLC chart.");
        var chart = $$"""
            <link rel="canonical" href="https://uncitral.un.org{{CloutGuaranteeIndex.CanonicalPath}}">
            <article><table>
            <tr><th>Abstract</th><th>Article(s)</th><th>Country</th></tr>
            <tr><td><a href="https://documents.un.org/symbol-explorer?s=A/CN.9/SER.C/ABSTRACTS/116&amp;i=A/CN.9/SER.C/ABSTRACTS/116_5966655">Official abstract</a> (No. 1139)</td><td>14 (2)</td><td>Tunisia</td></tr>
            </table></article>
            """;
        var row = Read(chart, "1139");
        if (row is null || row.Id != "uncitral-clout:1139" || row.DecisionDate.Length != 0 ||
            row.Details?.GetValueOrDefault("abstractIssue") != "116" || !row.Url.StartsWith("https://documents.un.org/symbol-explorer?", StringComparison.Ordinal))
            throw new Exception("CIGSLC must return the independently published issue for the exact case.");
        if (Read(chart, "139") is not null)
            throw new Exception("Part of a CLOUT number cannot select a case.");
        Failure("source-changed", () => Read(chart.Replace("116_5966655", "2190_5966655", StringComparison.Ordinal), "1139"));
        Failure("source-changed", () => Read(chart.Replace("documents.un.org", "docs.example.invalid", StringComparison.Ordinal), "1139"));

        SearchDocument? Read(string html, string number) => CloutGuaranteeIndex.Read(Encoding.UTF8.GetBytes(html), instrument, number, observed);
    }

    private static void Failure(string code, Action operation)
    {
        try { operation(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new Exception($"Expected CLOUT error {code}.");
    }

    private static void CheckLegislativeGuide(DateTimeOffset observed)
    {
        const string docket = "211/2011";
        const string pdf = "https://uncitral.un.org/sites/default/files/2026-03/esp_040711_ft.pdf";
        const string row = """
            <tr><td><a href="https://uncitral.un.org/sites/default/files/2026-03/esp_040711_ft.pdf">0</a></td>
            <td><p>Juzgado Mercantil A Coruña</p><p>nº 211/2011</p><p>Decision date: 04/07/2011</p></td>
            <td>-</td><td>Spain</td></tr>
            """;
        const string chart = """
            <link rel="canonical" href="https://uncitral.un.org/en/clout-abstracts-lgil">
            <main><article about="/en/clout-abstracts-lgil"><table>
            <tr><td>CLOUT number</td><td>Case title</td><td>Articles</td><td>Jurisdiction</td></tr>
            {CASES}
            </table></article></main>
            """;
        var record = Read(row);
        if (record is null || record.EsasNo != docket || record.KararNo.Length != 0 || record.DecisionDate != "2011-07-04" ||
            record.Details?.GetValueOrDefault("cloutNumberStatus") != "publisher-placeholder" ||
            record.Url != pdf || record.Sha256.Length != 64 || record.Text.Length != 0 ||
            Read(row.Replace(docket, "212/2011", StringComparison.Ordinal)) is not null)
            throw new Exception("UNCITRAL LGIL should verify the national docket and PDF link without emitting a CLOUT number.");
        CloutSearchClient.Validate(CloutSearchClient.Source, $"LGIL:{docket}", 1, new());
        Failure("source-changed", () => Read(row + row));
        Failure("source-changed", () => Read(row.Replace("uncitral.un.org/sites", "example.invalid/sites", StringComparison.Ordinal)));
        Failure("source-changed", () => Read(row.Replace(">0</a>", ">1</a>", StringComparison.Ordinal)));

        SearchDocument? Read(string rows) => CloutLegislativeGuideIndex.Read(
            Encoding.UTF8.GetBytes(chart.Replace("{CASES}", rows, StringComparison.Ordinal)), docket, observed);
    }
}
