using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed record TradeRemedyGazetteProof(string Issue, string Sha256, string SubjectProof);

internal static partial class TradeRemedyGazette
{
    private const int HeaderLength = 2200;
    private const int MastheadLength = 600;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static TradeRemedyGazetteProof Verify(TradeRemedyNotice expected, byte[] bytes,
        string product, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var pdf = expected.Address.AbsolutePath.EndsWith(".pdf", StringComparison.Ordinal);
        var text = pdf ? ReadPdf(bytes) : ReadHtml(bytes);
        var header = SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(text));
        header = header[..Math.Min(header.Length, HeaderLength)];
        var masthead = header[..Math.Min(header.Length, MastheadLength)];
        var date = SearchText.FoldTurkish(expected.Date.ToString("d MMMM yyyy", Turkish));
        var issue = GazetteIssue().Match(masthead).Groups["issue"].Value;
        var subjectInDocument = SameSubject(header, product);
        var linkedDecision = pdf && expected.Kind == "measure-decision" &&
            masthead.Contains("cumhurbaskani karari", StringComparison.Ordinal);
        if (!Regex.IsMatch(masthead, $@"(?<![0-9]){Regex.Escape(date)}(?![0-9])", RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(50)) || issue.Length == 0 || expected.ListedIssue is { } listed && listed != issue ||
            !Identity(header, expected) || !subjectInDocument && !linkedDecision)
            throw TradeRemedySearchClient.Unverified();
        return new(issue, Convert.ToHexStringLower(SHA256.HashData(bytes)),
            subjectInDocument ? "official-document-text" : "ministry-case-link");
    }

    private static bool Identity(string header, TradeRemedyNotice expected)
    {
        var matches = expected.Number.Contains('/') ? PublicationNumber().Matches(header) : DecisionNumber().Matches(header);
        return matches.Cast<Match>().Any(candidate => candidate.Groups["number"].Value == expected.Number);
    }

    private static bool SameSubject(string header, string product)
    {
        var words = Regex.Matches(SearchText.FoldTurkish(product), @"\p{L}{4,}", RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(50)).Cast<Match>().Select(match => match.Value)
            .Where(word => word is not ("veya" or "icin" or "mamul" or "ithalatinda"))
            .Select(word => word.Length >= 7 && (word.EndsWith("lar", StringComparison.Ordinal) ||
                word.EndsWith("ler", StringComparison.Ordinal)) ? word[..^3] : word)
            .Distinct().ToArray();
        return words.Length == 0 || words.Any(word => header.Contains(word, StringComparison.Ordinal));
    }

    private static string ReadHtml(byte[] data)
    {
        using var page = RegulatorPublicationMarkup.Parse(data);
        foreach (var unused in page.QuerySelectorAll("script,style"))
            unused.Remove();
        const string block = "p,div,h1,h2,h3,h4,td";
        var leaf = page.Body?.QuerySelectorAll(block).Where(node => node.QuerySelector(block) is null).Take(120).ToArray();
        return leaf is { Length: > 0 } ? string.Join(' ', leaf.Select(node => node.TextContent)) : page.Body?.TextContent ?? "";
    }

    private static string ReadPdf(byte[] data)
    {
        if (!data.AsSpan().StartsWith("%PDF-"u8))
            throw TradeRemedySearchClient.Unverified();
        using var pdf = PdfDocument.Open(data);
        return string.Join(' ', pdf.GetPages().Take(2).Select(page => ContentOrderTextExtractor.GetText(page)));
    }

    [GeneratedRegex(@"\bsayi\s*:\s*(?<issue>[1-9][0-9]{4,5})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex GazetteIssue();
    [GeneratedRegex(@"\b(?:teblig\s*)?(?:\(\s*)?(?:no|sayisi)\s*:\s*(?<number>[12][0-9]{3}/[1-9][0-9]{0,4})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PublicationNumber();
    [GeneratedRegex(@"\bkarar\s+(?:sayisi|no)\s*:\s*(?<number>[1-9][0-9]{0,5})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionNumber();
}
