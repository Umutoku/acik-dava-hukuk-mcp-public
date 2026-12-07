using AcikDava.HukukMcp;
using System.Text;

internal static class EcliBeChecks
{
    private const string Source = "ecli-be";
    private const string Identifier = "ECLI:BE:GHCC:2022:ARR.014";
    private const string Address = "https://fr.const-court.be/public/f/2022/2022-014f.pdf";

    internal static void Run()
    {
        EcliBeSearchClient.Validate(Source, Identifier, 1, new());
        Expect("invalid-query", () => EcliBeSearchClient.Validate(Source, "ECLI:BE:CASS:2022:ARR.014", 1, new()));
        Expect("invalid-query", () => EcliBeSearchClient.Validate(Source, "ECLI:BE:GHCC:2021:ARR.014", 1, new()));
        Expect("invalid-query", () => EcliBeSearchClient.Validate(Source, Identifier + "/next", 1, new()));
        Expect("unsupported-filter", () => EcliBeSearchClient.Validate(Source, Identifier, 2, new()));
        if (EcliBeSearchClient.Address(Identifier).AbsoluteUri != Address)
            throw new InvalidOperationException("The ECLI did not resolve to the official fixed PDF location.");

        var bytes = Judgment(Identifier, "14/2022", "3 février 2022");
        var row = Read(bytes);
        if (row is not { KararNo: Identifier, EsasNo: "7502, 7504, 7505", DecisionDate: "2022-02-03", Text.Length: 0, Sha256.Length: 64 } ||
            row.Url != Address || row.Details?["judgmentNumber"] != "14/2022" || row.Details["country"] != "BE")
            throw new InvalidOperationException("The PDF first-page metadata did not preserve the exact judgment or dossier identifiers.");

        Expect("source-changed", () => Read(Judgment(Identifier.Replace("014", "015"), "14/2022", "3 février 2022")));
        Expect("source-changed", () => Read(Judgment(Identifier, "13/2022", "3 février 2022")));
        Expect("source-changed", () => Read(Judgment(Identifier, "14/2022", "3 février 2023")));
        Expect("source-changed", () => Read("%PDF-not-a-document"u8.ToArray()));
        Console.WriteLine("Belgian ECLI OK · exact PDF header, date, docket and fingerprint · metadata only");
    }

    private static SearchDocument Read(byte[] bytes) => EcliBeSearchClient.Parse(bytes, Identifier, DateTimeOffset.UnixEpoch);

    private static byte[] Judgment(string ecli, string number, string date)
    {
        // PDF text uses WinAnsi, with accented characters written as octal escapes.
        var encodedDate = date.Replace("é", @"\351", StringComparison.Ordinal);
        var content = $$"""
            BT /F1 12 Tf 40 760 Td (Cour constitutionnelle) Tj
            0 -16 Td (Arr\352t n\260 {{number}}) Tj
            0 -16 Td (du {{encodedDate}}) Tj
            0 -16 Td (Num\351ros du r\364le : 7502, 7504 et 7505) Tj
            0 -32 Td (En cause : synthetic fixture) Tj
            0 -630 Td ({{ecli}}) Tj ET
            """;
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Count 1 /Kids [3 0 R] >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream"
        ];
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
            pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static void Expect(string code, Action operation)
    {
        try { operation(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected Belgian ECLI failure {code}.");
    }
}
