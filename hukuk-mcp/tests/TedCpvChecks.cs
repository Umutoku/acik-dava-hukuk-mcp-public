using System.Text;
using AcikDava.HukukMcp;

internal static class TedCpvChecks
{
    private const string ExampleCode = "60170000";
    private const string Row = "<tr><td class='hdlist1'><code>60170000</code></td><td class='hdlist2'><p>Hire of passenger transport vehicles with driver</p></td></tr>";
    private const string Fixture = """
        <link rel="canonical" href="https://docs.ted.europa.eu/eforms/latest/reference/code-lists/cpv.html">
        <article class="doc"><h1 class="page"><code>cpv</code> codelist</h1>
        <div id="preamble"><a href="http://publications.europa.eu/resource/dataset/cpv">CPV</a>
        <table><tr><td class="hdlist1">Version</td><td class="hdlist2">2008</td></tr></table></div>
        <section><h2 id="_codes">Codes</h2><table>__ROWS__</table></section></article>
        """;

    internal static void Run()
    {
        var html = Fixture.Replace("__ROWS__", Row, StringComparison.Ordinal);
        var result = Parse(html, ExampleCode);
        if (result is not { Code: ExampleCode, Language: "en", Version: "2008", Sha256.Length: 64 } ||
            result.Description != "Hire of passenger transport vehicles with driver" || result.SourceUrl != TedCpvPreview.SourceUrl)
            throw new InvalidOperationException("TED CPV preview must bind exact declared publication and code.");
        Expect("cpv-not-found", () => Parse(html, "60170001"));
        Expect("cpv-codelist-unverified", () => Parse(Fixture.Replace("__ROWS__", Row + Row, StringComparison.Ordinal), ExampleCode));
        Expect("cpv-codelist-unverified", () => Parse(html.Replace("docs.ted.europa.eu", "example.invalid", StringComparison.Ordinal), ExampleCode));
        Expect("invalid-parameters", () => TedCpvPreview.Preview([TedCpvPreview.Command, "--approve-html", "relative.html", "--code", ExampleCode]));
        Console.WriteLine("TED CPV preview OK · local approval · code and publication identity · duplicate or missing code isolated");
    }

    private static TedCpvResult Parse(string html, string code) => TedCpvPreview.Parse(Encoding.UTF8.GetBytes(html), code);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected TED CPV failure {code}.");
    }
}
