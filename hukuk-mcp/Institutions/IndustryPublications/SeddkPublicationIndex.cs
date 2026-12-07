using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class SeddkPublicationIndex
{
    internal static IReadOnlyList<IndustryPublicationRow> Read(byte[] bytes, IndustryPublicationSeries series)
    {
        var index = new Uri(series.IndexUrl);
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var expectedHeading = series.Kind switch
        {
            IndustryPublicationKind.SeddkDecision => "kurul kararlari",
            IndustryPublicationKind.SeddkRegulation => "yonetmelikler",
            _ => "genelge, teblig ve sektor duyurulari"
        };
        var article = html.QuerySelector("main article");
        if (article is null || !article.QuerySelectorAll("h2, h6").Any(h => Fold(h) == expectedHeading))
            throw IndustryPublicationSearchClient.Changed();

        var rows = series.Kind == IndustryPublicationKind.SeddkCircular
            ? ReadCirculars(article, index, series.Key) : ReadDatedRows(article, index, series);
        return rows.Count > 0
            ? rows.DistinctBy(row => (row.Number, row.Date, row.Address)).ToArray()
            : throw IndustryPublicationSearchClient.Changed();
    }

    private static List<IndustryPublicationRow> ReadDatedRows(IElement article, Uri index, IndustryPublicationSeries series)
    {
        var rows = new List<IndustryPublicationRow>();
        foreach (var row in article.QuerySelectorAll("table.has-icon tbody tr"))
        {
            var cells = row.Children.Where(cell => cell.LocalName == "td").ToArray();
            var anchor = cells.Length == 2 ? cells[0].QuerySelector("a[href]") : null;
            if (anchor is null || !IndustryPublicationDate.TryRead(Compact(cells[1]), out var listedOn))
                continue;
            var title = Compact(anchor);
            var address = Address(index, anchor);
            if (!ValidTitle(title) || address is null)
                continue;
            if (address.IdnHost is LegislativeSources.GazetteHost or LegislativeSources.GazetteAlias &&
                !address.AbsolutePath.Split('/')[^1].StartsWith(listedOn.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-", StringComparison.Ordinal))
                continue;
            var decision = series.Kind == IndustryPublicationKind.SeddkDecision;
            var folded = SearchText.FoldTurkish(title);
            var number = decision ? DecisionNumber().Match(folded).Groups["number"].Value : "";
            var titleDay = decision ? EmbeddedDate().Match(folded).Groups["date"].Value : "";
            var day = IndustryPublicationDate.TryRead(titleDay, out var writtenOn) ? writtenOn : listedOn;
            rows.Add(new(series.Key, number, day, title, address)
            {
                ListedDate = listedOn != day ? listedOn : null,
                FileType = IsLocalPdf(address) ? RegulatorDecisionDocument.PdfMediaType : null
            });
        }
        return rows;
    }

    private static List<IndustryPublicationRow> ReadCirculars(IElement article, Uri index, string series)
    {
        var rows = new List<IndustryPublicationRow>();
        foreach (var table in article.QuerySelectorAll(".simple-accordion-item table.has-icon"))
        {
            var parent = table.Closest(".simple-accordion-item");
            var year = parent?.QuerySelector("h3") is { } heading ? Compact(heading) : "";
            if (year.Length != 4 || !year.All(char.IsAsciiDigit))
                continue;
            var circular = false;
            foreach (var row in table.QuerySelectorAll("tbody tr"))
            {
                if (row.QuerySelector("th h4") is { } section)
                    circular = Fold(section) is "genelge" or "genelgeler";
                if (!circular || row.QuerySelector("td a[href]") is not { } anchor)
                    continue;
                var title = Compact(anchor);
                var address = Address(index, anchor);
                if (!ValidTitle(title) || address is null)
                    continue;
                var folded = SearchText.FoldTurkish(title);
                var number = CircularEndNumber().Match(folded).Groups["number"].Value;
                if (number.Length == 0)
                    number = CircularTypedNumber().Matches(folded).Select(match => match.Groups["number"].Value)
                        .LastOrDefault(value => value.StartsWith(year + "/", StringComparison.Ordinal)) ?? "";
                if (!IndustryPublicationQuery.IsNumber(number) || !number.StartsWith(year + "/", StringComparison.Ordinal))
                    continue;
                rows.Add(new(series, number, null, title, address)
                {
                    FileType = IsLocalPdf(address) ? RegulatorDecisionDocument.PdfMediaType : null
                });
            }
        }
        return rows;
    }

    private static string Compact(IElement element) => RegulatorPublicationMarkup.Compact(element.TextContent);
    private static string Fold(IElement element) => SearchText.FoldTurkish(Compact(element));
    private static bool ValidTitle(string title) => title is { Length: >= 3 and <= 500 };

    private static Uri? Address(Uri index, IElement anchor)
    {
        var link = anchor.GetAttribute("href")?.Trim();
        if (link is not { Length: > 0 and <= 800 } || !Uri.TryCreate(index, link, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 || uri.Fragment.Length != 0)
            return null;
        return IsLocalPdf(uri) || uri.IdnHost is LegislativeSources.GazetteHost or LegislativeSources.GazetteAlias &&
            GazettePath().IsMatch(uri.AbsolutePath) ? uri : null;
    }

    private static bool IsLocalPdf(Uri address)
    {
        var path = Uri.UnescapeDataString(address.AbsolutePath);
        return address.IdnHost is OfficialBudgetHosts.Seddk or OfficialBudgetHosts.SeddkAlias &&
            SeddkPath().IsMatch(path) && !path.Contains('%') && !path.Any(char.IsControl);
    }

    [GeneratedRegex(@"\b(?<number>[1-9][0-9]{0,6})\s+sayili\s+kurul\s+karari\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionNumber();

    [GeneratedRegex(@"\b(?<date>[0-9]{1,2}[./][0-9]{1,2}[./][0-9]{4})\s+tarih", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EmbeddedDate();

    [GeneratedRegex(@"\((?<number>[12][0-9]{3}/[1-9][0-9]{0,5})\)\s*(?:\z|\()", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CircularEndNumber();

    [GeneratedRegex(@"\b(?<number>[12][0-9]{3}/[1-9][0-9]{0,5})\s+sayili\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CircularTypedNumber();

    [GeneratedRegex(@"\A/(?:upload|UploadContent/Documents)/(?:[\p{L}\p{N} _.,()\-']+/)*[\p{L}\p{N} _.,()\-']+\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex SeddkPath();

    [GeneratedRegex(@"\A/eskiler/[12][0-9]{3}/[01][0-9]/[12][0-9]{7}-[0-9]{1,4}\.(?:htm|pdf)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex GazettePath();
}
