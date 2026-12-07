using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class SayistayAuditPortal
{
    internal const int PageSize = 10;
    private const string ReportPath = "/reports/";
    private const string PdfPath = ReportPath + "download/";
    private const string ReportFilter = "form[method=get i] input[name=searchText]";
    private static readonly Uri Origin = new(SayistayAuditSearchClient.Origin);
    private static readonly Regex ReportSlug = new(
        @"\A[A-Za-z0-9]{10}-[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal static (IReadOnlyList<AuditReportLink> Rows, bool HasMore) ParseList(byte[] bytes, string categoryPath, int year, int page)
    {
        using var html = Parse(bytes);
        var form = html.QuerySelector(ReportFilter)?.Closest("form");
        if (form?.GetAttribute("action") != categoryPath || form.QuerySelector("select[name=yil]") is null)
            throw SayistayAuditSearchClient.Changed();

        var found = new List<AuditReportLink>();
        var hasMore = false;
        var wantedYear = year.ToString(CultureInfo.InvariantCulture);
        foreach (var link in html.QuerySelectorAll("li a[href]"))
        {
            if (!TryOfficialUri(link.GetAttribute("href"), out var uri))
                continue;
            if (uri.AbsolutePath == categoryPath && NextPage(uri.Query, page))
                hasMore = true;
            if (!uri.AbsolutePath.StartsWith(ReportPath, StringComparison.Ordinal) || uri.Query.Length != 0)
                continue;
            var slug = uri.AbsolutePath[ReportPath.Length..];
            if (slug.Length > 250 || !ReportSlug.IsMatch(slug))
                continue;
            var title = Compact(link.TextContent);
            if (!title.EndsWith(" " + wantedYear, StringComparison.Ordinal) || title.Length is <= 5 or > 350)
                throw SayistayAuditSearchClient.Changed();
            found.Add(new(slug, title[..^5], uri));
        }

        var rows = found.DistinctBy(report => report.Slug).ToArray();
        if (rows.Length > PageSize)
            throw SayistayAuditSearchClient.Changed();
        return (rows, hasMore);
    }

    internal static Uri FindPdf(byte[] bytes, AuditReportLink report)
    {
        using var html = Parse(bytes);
        var path = PdfPath + report.Slug;
        foreach (var link in html.QuerySelectorAll("a[href]"))
            if (TryOfficialUri(link.GetAttribute("href"), out var uri) && uri.AbsolutePath == path && uri.Query.Length == 0)
                return uri;
        throw SayistayAuditSearchClient.Changed();
    }

    internal static string Compact(string value) => Whitespace.Replace(value, " ").Trim();

    private static bool NextPage(string query, int current) => query.TrimStart('?').Split('&').Any(field =>
        field.StartsWith("page=", StringComparison.Ordinal) &&
        int.TryParse(field.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > current);

    private static bool TryOfficialUri(string? address, out Uri uri)
    {
        uri = Origin;
        if (string.IsNullOrWhiteSpace(address) || !Uri.TryCreate(Origin, address.Trim(), out var parsed) ||
            parsed.Scheme != Uri.UriSchemeHttps || parsed.IdnHost != Origin.IdnHost || !parsed.IsDefaultPort ||
            parsed.UserInfo.Length != 0 || parsed.Fragment.Length != 0)
            return false;
        uri = parsed;
        return true;
    }

    private static AngleSharp.Html.Dom.IHtmlDocument Parse(byte[] bytes)
    {
        try
        {
            return new HtmlParser().ParseDocument(new UTF8Encoding(false, true).GetString(bytes));
        }
        catch (DecoderFallbackException)
        {
            throw SayistayAuditSearchClient.Changed();
        }
    }
}

internal sealed record AuditReportLink(string Slug, string Institution, Uri Page)
{
    internal SearchDocument ToDocument(string category, int year, DateTimeOffset now, AuditPdfEvidence? evidence = null,
        Uri? pdf = null, ResearchFailure? unavailable = null)
    {
        var yearText = year.ToString(CultureInfo.InvariantCulture);
        var details = new Dictionary<string, string>
        {
            ["auditCategory"] = category, ["auditYear"] = yearText, ["institution"] = Institution, ["reportPage"] = Page.AbsoluteUri
        };
        if (evidence?.Finding is { } finding)
        {
            details["finding"] = finding.Title;
            details["findingPdfPage"] = finding.Page.ToString(CultureInfo.InvariantCulture);
        }
        if (evidence?.OpinionPage is { } opinionPage)
            details["opinionPdfPage"] = opinionPage.ToString(CultureInfo.InvariantCulture);
        if (pdf is not null)
            details["downloadUrl"] = pdf.AbsoluteUri;
        if (unavailable is not null)
        {
            details["pdfStatus"] = unavailable.Code;
            if (unavailable.RetryAt is { } retryAt)
                details["retryAt"] = retryAt.ToString("O", CultureInfo.InvariantCulture);
        }

        return new(SayistayAuditSearchClient.Source + ":" + Slug, SayistayAuditSearchClient.Source, Institution + " " + yearText,
            evidence is not null && pdf is not null ? pdf.AbsoluteUri : Page.AbsoluteUri,
            Institution, "", "", "", now, evidence?.Sha256 ?? "") { Details = details };
    }
}
