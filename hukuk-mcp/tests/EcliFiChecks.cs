using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class EcliFiChecks
{
    private const string Kko = "ECLI:FI:KKO:2024:65";
    private const string Kho = "ECLI:FI:KHO:2024:65";
    private const string KkoUrl = "https://www.finlex.fi/fi/oikeuskaytanto/korkein-oikeus/ennakkopaatokset/2024/65";
    private const string KhoUrl = "https://www.finlex.fi/fi/oikeuskaytanto/korkein-hallinto-oikeus/ennakkopaatokset/2024/65";

    internal static void Run()
    {
        EcliFiSearchClient.Validate(EcliFiSearchClient.Source, Kko, 1, new());
        Expect("invalid-query", () => EcliFiSearchClient.Validate(EcliFiSearchClient.Source, "ECLI:FI:KHO:2010:T3764", 1, new()));
        Expect("invalid-query", () => EcliFiSearchClient.Validate(EcliFiSearchClient.Source, "ECLI:FI:KKO:2024:0065", 1, new()));
        Expect("unsupported-filter", () => EcliFiSearchClient.Validate(EcliFiSearchClient.Source, Kko, 2, new()));
        if (EcliFiSearchClient.Address(Kko.ToLowerInvariant()).AbsoluteUri != KkoUrl || EcliFiSearchClient.Address(Kho).AbsoluteUri != KhoUrl)
            throw new InvalidOperationException("Finnish ECLI resolution must use the correct Finnish publisher route.");

        var kkoMetadata = Metadata(Kko, "2024-10-31", "1610");
        var kkoPage = Page(KkoUrl, "KKO:2024:65", kkoMetadata, kkoMetadata);
        var kkoResult = EcliFiSearchClient.Parse(kkoPage, Kko, DateTimeOffset.UnixEpoch);
        var publicResult = JsonSerializer.Serialize(kkoResult);
        if (kkoResult.Details is not { } kkoDetails || kkoDetails["proof"] != "official-finlex-precedent-html" ||
            kkoDetails["ecli"] != Kko || kkoDetails["ledgerNumber"] != "1610" || kkoDetails["courtCode"] != "KKO" ||
            kkoResult.Sha256 != Convert.ToHexStringLower(SHA256.HashData(kkoPage)) ||
            publicResult.Contains("SensitiveMaterial", StringComparison.Ordinal))
            throw new InvalidOperationException("Finnish Supreme Court ECLI must preserve metadata and omit the public case body.");

        var khoPage = Page(KhoUrl, "KHO:2024:65", Metadata(Kho, "2024-04-25", "1187"));
        var khoResult = EcliFiSearchClient.Parse(khoPage, Kho, DateTimeOffset.UnixEpoch);
        if (khoResult.Details is not { } khoDetails || khoDetails["courtCode"] != "KHO" || khoDetails["ecli"] != Kho ||
            khoDetails["ledgerNumber"] != "1187")
            throw new InvalidOperationException("Finnish Supreme Administrative Court metadata must stay separate from KKO.");

        Expect("source-changed", () => EcliFiSearchClient.Parse(Page(KhoUrl, "KKO:2024:65", kkoMetadata), Kko, DateTimeOffset.UnixEpoch));
        Expect("source-changed", () => EcliFiSearchClient.Parse(Page(KkoUrl, "KKO:2024:65", Metadata(Kho, "2024-10-31", "1610")),
            Kko, DateTimeOffset.UnixEpoch));
        Expect("source-changed", () => EcliFiSearchClient.Parse(Page(KkoUrl, "KKO:2024:65", kkoMetadata,
            Metadata(Kko, "2024-01-05", "1610")), Kko, DateTimeOffset.UnixEpoch));
        Expect("source-changed", () => EcliFiSearchClient.Parse(Page(KkoUrl, "KKO:2024:65", Metadata(Kko, "2023-12-31", "1610")),
            Kko, DateTimeOffset.UnixEpoch));
        Expect("source-changed", () => EcliFiSearchClient.Parse(Page(KkoUrl, "KKO:2024:65"), Kko, DateTimeOffset.UnixEpoch));
        Console.WriteLine("Finlex ECLI OK · exact KKO/KHO canonical routes, publisher metadata agreement, digest and no body");
    }

    private static object Metadata(string ecli, string date, string ledger) => Element("dl", null,
        new { children = new[] {
            Term("Tapausvuosi", 2024),
            Term("Antopäivä", new[] { Element("time", null, new { dateTime = date, children = date }) }),
            Term("Taltio", ledger),
            Term("ECLI-tunnus", Element("div", null, new { children = new[] { Element("span", null, new { children = ecli }) } }))
        } });

    private static object Term(string label, object value) => Element("$component", label,
        new { children = new[] { Element("dt", null, new { children = label }), Element("dd", null, new { children = value }) } });

    private static object Element(string name, string? key, object properties) => new object?[] { "$", name, key, properties };

    private static byte[] Page(string canonical, string title, params object[] metadata)
    {
        var state = string.Concat(metadata.Select((row, index) => $"{index:x}:{JsonSerializer.Serialize(row)}\n"));
        var script = JsonSerializer.Serialize(new object[] { 1, state });
        return Encoding.UTF8.GetBytes($"""
            <!doctype html><html><head><title>{title} | Finlex</title><link rel="canonical" href="{canonical}"></head>
            <body>SensitiveMaterial ECLI:FI:KKO:2024:65 <script>self.__next_f.push({script})</script></body></html>
            """);
    }

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected Finlex ECLI handler to return {code}.");
    }
}
