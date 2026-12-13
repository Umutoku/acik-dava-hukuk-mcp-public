using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed partial class PortalJudgmentReader(OfficialTransport transport, TimeProvider clock)
{
    internal const string Dispute = "uyusmazlik";
    internal const string Sayistay = "sayistay-daire";

    internal static bool IsDisputeKey(string key) => DisputeKey().IsMatch(key);

    internal async Task<SearchDocument> Read(SearchDocument source, Action authorize, CancellationToken token)
    {
        var dispute = source.Source == Dispute;
        var key = source.Id[(source.Id.IndexOf(':') + 1)..];
        var url = dispute
            ? source.Url
            : SayistaySearchClient.Origin + "/KararlarDaire/Detay/" + key;
        if (!string.Equals(source.Url, url, StringComparison.Ordinal) ||
            dispute && (!DisputeUrl().IsMatch(url) || key != $"{source.EsasNo}:{source.KararNo}"))
            throw CourtDecisionEvidence.Mismatch();

        var media = dispute ? "application/pdf" : "text/html";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        var bytes = await transport.Fetch(request, 3 * 1024 * 1024, media, token, authorize);
        return dispute ? ReadDispute(source, bytes, token) : ReadSayistay(source, bytes, token);
    }

    private SearchDocument ReadDispute(SearchDocument source, byte[] bytes, CancellationToken token)
    {
        var document = CourtDecisionEvidence.Build(source, bytes, "application/pdf", clock, token);
        var header = SearchText.FoldTurkish(document.Text[..Math.Min(550, document.Text.Length)]);
        var date = DecisionDate().Match(header).Groups[1].Value;
        if (!CourtDecisionEvidence.SameDate(date.Replace('/', '.'), source.DecisionDate) ||
            !header.Contains("uyusmazlik mahkemesi", StringComparison.Ordinal) ||
            !HeaderNumber(header, "esas", source.EsasNo) || !HeaderNumber(header, "karar", source.KararNo))
            throw CourtDecisionEvidence.Mismatch();
        return document;
    }

    private static bool HeaderNumber(string header, string label, string expected) =>
        Regex.IsMatch(header, $@"\b{label}\s*(?:no(?:su)?|sayisi)?\s*:\s*{Regex.Escape(expected)}(?![0-9])",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    private SearchDocument ReadSayistay(SearchDocument source, byte[] bytes, CancellationToken token)
    {
        using var html = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        var bodies = html.QuerySelectorAll("#metin");
        if (bodies.Length != 1)
            throw CourtDecisionEvidence.Changed();
        var container = bodies[0].ParentElement?.ParentElement ?? throw CourtDecisionEvidence.Changed();
        string? Field(string label)
        {
            var rows = container.QuerySelectorAll(".row")
                .Where(row => row.QuerySelector(".col-3")?.TextContent.Trim() == label).ToArray();
            return rows.Length == 1 ? rows[0].QuerySelector(".col-9")?.TextContent.Trim() : null;
        }
        if (!CourtDecisionEvidence.SameCourt(Field("Daire"), source.Court) ||
            Field("Karar No") != source.KararNo ||
            !CourtDecisionEvidence.SameDate(Field("Karar Tarihi"), source.DecisionDate))
            throw CourtDecisionEvidence.Mismatch();
        var document = CourtDecisionEvidence.Build(source, Encoding.UTF8.GetBytes(bodies[0].OuterHtml), "text/html", clock, token);
        return document with { Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) };
    }

    [GeneratedRegex(@"\A[0-9]{4}/[0-9]{1,12}:[0-9]{4}/[0-9]{1,12}\z")]
    private static partial Regex DisputeKey();

    [GeneratedRegex(@"\Ahttps://kararlar\.uyusmazlik\.gov\.tr/Uploads/[0-9]{4}-[0-9]{1,12}\.pdf\z")]
    private static partial Regex DisputeUrl();

    [GeneratedRegex(@"\bkarar[ \t]+(?:tr|tarihi)[ \t]*:[ \t]*([0-9]{1,2}[/\.][0-9]{1,2}[/\.][0-9]{4})")]
    private static partial Regex DecisionDate();
}
