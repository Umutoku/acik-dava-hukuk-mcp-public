using System.Text.Json;
using AcikDava.HukukMcp;

internal static class IloCeacrPdfChecks
{
    private const string CountryIndex = """
        Index of comments by country
        Tunisia
        C029 ............. 296
        Türkiye
        C087 ............. 297
        C098 ............. 304
        Turkmenistan
        C029 ............. 470
        """;

    internal static void Run(string directory)
    {
        if (IloCeacrPdfPreview.FindCountryIndexPage(CountryIndex, "C087") != 297 ||
            IloCeacrPdfPreview.FindCountryIndexPage(CountryIndex, "C098") != 304)
            throw new InvalidOperationException("ILO CEACR observation lost the country and convention index proof.");
        Expect("ilo-ceacr-observation-not-indexed", () => IloCeacrPdfPreview.FindCountryIndexPage(CountryIndex, "C029"));
        Expect("ilo-ceacr-identity-unverified", () => IloCeacrPdfPreview.FindCountryIndexPage(
            CountryIndex.Replace("C098 ............. 304", "C087 ............. 304", StringComparison.Ordinal), "C087"));
        Expect("ilo-ceacr-identity-unverified", () => IloCeacrPdfPreview.FindCountryIndexPage(
            CountryIndex.Replace("Türkiye", "Türkiye (unverified)", StringComparison.Ordinal), "C087"));

        Directory.CreateDirectory(directory);
        var wrongEdition = Path.Combine(directory, "ceacr-2026.pdf");
        File.WriteAllText(wrongEdition, "%PDF-1.7 \nUnverified edition\n");
        VerifyCliError(wrongEdition, "C087", "ilo-ceacr-identity-unverified");
        VerifyCliError("ceacr-2026.pdf", "C087", "invalid-parameters");
        VerifyCliError(wrongEdition, "87", "invalid-parameters");
        Console.WriteLine("ILO CEACR PDF OK · exact report fingerprint and explicit local path · country-scoped index");
    }

    private static void VerifyCliError(string path, string convention, string expectedCode)
    {
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var exit = IloCeacrPdfPreview.Run([IloCeacrPdfPreview.Command, "--approve-pdf", path, "--convention", convention], output, errors);
        using var error = JsonDocument.Parse(errors.ToString());
        if (exit != 2 || output.GetStringBuilder().Length > 0 || error.RootElement.GetProperty("code").GetString() != expectedCode)
            throw new InvalidOperationException("Unverified ILO CEACR input produced an observation.");
    }

    private static void Expect(string code, Action check)
    {
        try { check(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code} from the ILO CEACR index.");
    }
}
