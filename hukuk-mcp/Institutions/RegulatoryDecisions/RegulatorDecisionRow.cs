using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed record RegulatorDecisionRow(string Number, DateOnly Date, string Title, Uri Document,
    DateOnly? PublishedOn = null, string? Unit = null, string? GazetteIssue = null,
    string? MediaType = RegulatorDecisionDocument.PdfMediaType)
{
    internal string IsoDate => Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal static partial class RegulatorPublicationMarkup
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private const int TurkishWindows = 1254;

    internal static IHtmlDocument Parse(byte[] bytes)
    {
        string html;
        try
        {
            html = Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            html = CodePagesEncodingProvider.Instance.GetEncoding(TurkishWindows)!.GetString(bytes);
        }
        return new HtmlParser().ParseDocument(html);
    }

    internal static Uri? SameHostAddress(Uri origin, IElement anchor, Regex permittedPath)
    {
        var href = anchor.GetAttribute("href");
        if (string.IsNullOrWhiteSpace(href) || href.Length > 800 || !Uri.TryCreate(origin, href, out var address) ||
            address.Scheme != Uri.UriSchemeHttps || address.IdnHost != origin.IdnHost || !address.IsDefaultPort ||
            address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            return null;
        var path = Uri.UnescapeDataString(address.AbsolutePath);
        return permittedPath.IsMatch(path) && !path.Contains('\\') && !path.Any(char.IsControl) ? address : null;
    }

    internal static bool TryDay(string value, out DateOnly day) =>
        DateOnly.TryParseExact(value.Trim(), ["dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out day) && day.Year is >= 1990 and <= 2200;

    internal static string Compact(string text) => Spaces().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Spaces();
}
