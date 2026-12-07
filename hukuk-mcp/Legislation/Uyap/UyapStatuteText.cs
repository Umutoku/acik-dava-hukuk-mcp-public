using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed partial record UyapStatuteText(
    IReadOnlyDictionary<string, IReadOnlyList<UyapTextBlock>> Articles, string Sha256,
    string? GazetteDate, string? GazetteNumber, int Version)
{
    private const int MaximumHtmlBytes = 4 * 1024 * 1024;
    private const string Blocks = "p,h1,h2,h3,h4,h5,h6,li,td";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static UyapStatuteText Read(byte[] bytes, UyapStatuteRequest request, CancellationToken token)
    {
        try
        {
            using var response = JsonDocument.Parse(bytes);
            var data = UyapStatuteClient.OpenData(response);
            var content = data.ValueKind == JsonValueKind.String ? data : data.GetProperty("content");
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("mimeType", out var media) && media.GetString() != "text/html")
                throw UyapStatuteClient.Changed();
            var raw = content.GetString() ?? "";
            var markup = raw.AsSpan().TrimStart().StartsWith("<", StringComparison.Ordinal) ?
                StrictUtf8.GetBytes(raw) : content.GetBytesFromBase64();
            if (markup.Length == 0 || markup.Length > MaximumHtmlBytes)
                throw UyapStatuteClient.Changed();
            var version = data.ValueKind == JsonValueKind.Object &&
                int.TryParse(UyapStatuteTree.Field(data, "version"), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                ? parsed : 0;
            return Parse(markup, request, version, token);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or DecoderFallbackException)
        {
            throw UyapStatuteClient.Changed();
        }
    }

    private static UyapStatuteText Parse(byte[] markup, UyapStatuteRequest request, int version, CancellationToken token)
    {
        using var html = new HtmlParser().ParseDocument(StrictUtf8.GetString(markup));
        foreach (var skipped in html.QuerySelectorAll("script, style, iframe, object, embed, noscript, template, [hidden], [style*='mso-element:footnote'], a[href^='#_ftn'], a[name^='_ftn']"))
            skipped.Remove();

        var articleBlocks = new Dictionary<string, IReadOnlyList<UyapTextBlock>>(StringComparer.Ordinal);
        var pending = new List<UyapTextBlock>();
        string? activeAddress = null;
        string? lawNumber = null;
        string? gazetteDate = null;
        string? gazetteNumber = null;
        foreach (var element in html.QuerySelectorAll(Blocks))
        {
            token.ThrowIfCancellationRequested();
            if (element.QuerySelector(Blocks) is not null)
                continue;
            var line = Compact(element.TextContent);
            if (line.Length == 0)
                continue;
            if (EndOfStatute().IsMatch(SearchText.FoldTurkish(line)))
                break;
            var match = Header().Match(line);
            if (match.Success)
            {
                CompleteArticle(hasNextArticle: true);
                activeAddress = ArticleAddress.Key(match.Groups["kind"].Value, match.Groups["number"].Value);
                var firstText = line[match.Length..].TrimStart();
                if (firstText.Length > 0)
                    pending.Add(new(firstText, Caption: false, Paragraph: element.LocalName == "p"));
            }
            else if (activeAddress is not null)
            {
                var heading = element.LocalName is "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
                var boldCaption = line.Length < 200 && Caption().IsMatch(line) && EmphasizedText(element) == line;
                pending.Add(new(line, heading || boldCaption, element.LocalName == "p"));
            }
            else
            {
                var matchedNumber = LawNumber().Match(line);
                if (matchedNumber.Success)
                {
                    if (lawNumber is not null)
                        throw UyapStatuteClient.Changed();
                    lawNumber = matchedNumber.Groups["number"].Value;
                }
                var published = GazetteReference().Match(line);
                if (published.Success && DateOnly.TryParseExact(published.Groups["date"].Value,
                    ["d/M/yyyy", "d.M.yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                {
                    gazetteDate = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    gazetteNumber = published.Groups["number"].Value;
                }
            }
        }
        CompleteArticle(hasNextArticle: false);
        if (lawNumber is null || articleBlocks.Count == 0)
            throw UyapStatuteClient.Changed();
        if (lawNumber != request.LawNumber)
            throw UyapStatuteClient.IdentityUnverified();
        return new(articleBlocks, Convert.ToHexStringLower(SHA256.HashData(markup)), gazetteDate, gazetteNumber, version);

        void CompleteArticle(bool hasNextArticle)
        {
            if (activeAddress is null)
                return;
            if (hasNextArticle)
            {
                while (pending.Count > 0 && pending[^1].Caption)
                    pending.RemoveAt(pending.Count - 1);
            }
            if (!articleBlocks.TryAdd(activeAddress, pending.ToArray()))
                throw UyapStatuteClient.UnverifiedBoundary();
            pending.Clear();
        }
    }

    private static string EmphasizedText(IElement element) => Compact(string.Join(" ",
        element.QuerySelectorAll("b,strong").Where(node => node.ParentElement?.Closest("b,strong") is null)
            .Select(node => node.TextContent)));

    internal static int FindPhrase(string text, string phrase) =>
        Turkish.CompareInfo.IndexOf(text, Compact(phrase), CompareOptions.IgnoreCase);

    private static string Compact(string value) => Spaces().Replace(value, " ").Trim();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
    [GeneratedRegex(@"^(?:(?<kind>ek|ge[cç][iİı]c[iİı]|m[uü]kerrer)[ ]+)?madde[ ]+(?<number>[1-9][0-9]{0,4}(?:/[A-Z])?)[ ]*[-–—:]",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Header();
    [GeneratedRegex(@"^kanun[ ]+numaras[ıi][ ]*:[ ]*(?<number>[1-9][0-9]{0,5})\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex LawNumber();
    [GeneratedRegex(@"^yay[ıi]mland[ıi][ğg][ıi][ ]+resm[îi][ ]+gazete[ ]*:?[ ]*tarih[ ]*:[ ]*(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})[ ]+say[ıi][ ]*:[ ]*(?<number>[0-9]{1,6})\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex GazetteReference();
    [GeneratedRegex(@"^(?!\([1-9][0-9]*\)|[a-zçğıöşü]\))\S.*[^.!?;:]$", RegexOptions.CultureInvariant)]
    private static partial Regex Caption();
    [GeneratedRegex(@"^(?:[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4} tarihli(?: ve)? )?(?:bu|[0-9]{1,6} sayili) kanuna (?:islenemeyen|ek ve degisiklik)",
        RegexOptions.CultureInvariant)]
    private static partial Regex EndOfStatute();
}

internal sealed record UyapTextBlock(string Text, bool Caption, bool Paragraph);
