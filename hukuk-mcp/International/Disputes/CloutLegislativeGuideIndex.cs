using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class CloutLegislativeGuideIndex
{
    internal const string Prefix = "LGIL:";
    internal const string Scope = "uncitral-lgil-national-docket";
    private const string Path = "/en/clout-abstracts-lgil";
    private const string Placeholder = "0";
    private const string DocketLabel = "nº ";
    private const string DateLabel = "Decision date: ";
    private const string Origin = "https://" + OfficialBudgetHosts.Uncitral;
    internal static readonly Uri Address = new(Origin + Path);

    internal static string? Docket(string query) => query.StartsWith(Prefix, StringComparison.Ordinal) &&
        DocketPattern().IsMatch(query.AsSpan(Prefix.Length)) ? query[Prefix.Length..] : null;

    internal static SearchDocument? Read(byte[] html, string docket, DateTimeOffset retrievedAt)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(html));
        var canonical = document.QuerySelectorAll("head link[rel='canonical']");
        var tables = document.QuerySelectorAll($"main article[about='{Path}'] table");
        var index = tables.Where(IsGuideTable).ToArray();
        if (canonical.Length != 1 || canonical[0].GetAttribute("href") != Address.AbsoluteUri || index.Length != 1)
            throw Changed();

        var matches = index[0].QuerySelectorAll("tr").Skip(1)
            .Select(row => row.Children.Where(cell => cell.LocalName == "td").ToArray())
            .Where(columns => columns.Length == 4 && columns[1].QuerySelectorAll("p")
                .Any(paragraph => Compact(paragraph.TextContent) == DocketLabel + docket))
            .Take(2).ToArray();
        if (matches.Length == 0)
            return null;
        if (matches is not [var cells])
            throw Changed();

        var descriptions = cells[1].QuerySelectorAll("p").Select(paragraph => Compact(paragraph.TextContent)).ToArray();
        var country = Compact(cells[3].TextContent);
        var publishedLinks = cells[0].QuerySelectorAll("a[href]");
        if (descriptions is not [var court, var nativeDocket, var printedDate] ||
            nativeDocket != DocketLabel + docket || country != "Spain" ||
            !court.StartsWith("Juzgado Mercantil ", StringComparison.Ordinal) || court.Length > 100 ||
            !printedDate.StartsWith(DateLabel, StringComparison.Ordinal) ||
            !DateOnly.TryParseExact(printedDate[DateLabel.Length..], "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            publishedLinks.Length != 1 || Compact(publishedLinks[0].TextContent) != Placeholder ||
            !Uri.TryCreate(publishedLinks[0].GetAttribute("href"), UriKind.Absolute, out var pdf) ||
            !PdfPattern().IsMatch(pdf.AbsoluteUri))
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-uncitral-lgil-native-docket",
            ["instrument"] = "LGIL",
            ["country"] = country,
            ["nativeDocket"] = docket,
            ["cloutNumberStatus"] = "publisher-placeholder",
            ["documentType"] = "linked-national-judgment-pdf",
            ["indexEvidenceUrl"] = Address.AbsoluteUri,
            ["digestScope"] = "publisher-index-html"
        };
        return new($"{CloutSearchClient.Source}:lgil:ES:{docket}", CloutSearchClient.Source, $"{court} · {docket}",
            pdf.AbsoluteUri, court, docket, "", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), retrievedAt,
            Convert.ToHexStringLower(SHA256.HashData(html))) { Details = details };
    }

    private static bool IsGuideTable(IElement table) =>
        table.QuerySelector("tr")?.Children.Select(cell => Compact(cell.TextContent))
            .SequenceEqual(["CLOUT number", "Case title", "Articles", "Jurisdiction"]) == true;

    private static string Compact(string text) => RegulatorPublicationMarkup.Compact(text);

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.CloutGuideResponse));

    [GeneratedRegex(@"\A[1-9][0-9]{0,5}/(?:19|20)[0-9]{2}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocketPattern();

    [GeneratedRegex(@"\Ahttps://uncitral\.un\.org/sites/default/files/[0-9]{4}-[0-9]{2}/esp_[0-9]{6}_ft\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PdfPattern();
}
