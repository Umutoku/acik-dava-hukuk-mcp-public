using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.InternationalDisputeSearchClient;
using static AcikDava.HukukMcp.RegulatorPublicationMarkup;

namespace AcikDava.HukukMcp;

internal static partial class InternationalDisputeHtml
{
    internal const string WtoCaseScope = "wto-dispute-summary";
    internal const string IcsidCaseScope = "icsid-case-record";
    internal const string IcsidAwardScope = "icsid-published-award";
    internal const string WtoPublisher = "World Trade Organization";
    private const string IcsidPublisher = "International Centre for Settlement of Investment Disputes";
    private const string IcsidFiles = "icsidfiles.worldbank.org";
    private const string IcsidProof = "official-icsid-public-register";

    internal static SearchPage WtoCase(Lookup lookup, byte[] bytes, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var title = Meta(html, "meta[property='og:title']");
        var prefix = $"WTO | dispute settlement - {lookup.Number}: ";
        if (!title.StartsWith(prefix, StringComparison.Ordinal) || title.Length <= prefix.Length || title.Length > 500 ||
            html.QuerySelector(".centerCol h2#summary") is null)
            throw Changed();

        var details = new Dictionary<string, string>
        {
            ["documentKind"] = WtoCaseScope,
            ["proof"] = "official-wto-dispute-page",
            ["caseNumber"] = lookup.Number,
            ["termsUrl"] = "https://www.wto.org/english/info_e/copyrights_permissions_e.htm"
        };
        var consultation = WtoConsultation().Match(Meta(html, "meta[property='og:description']"));
        if (consultation.Success && TryEnglishDate(consultation.Groups["date"].Value, out var date))
            details["consultationsRequestedOn"] = date;
        return new([new SearchDocument($"{WtoSource}:{lookup.Number}", WtoSource, title[prefix.Length..],
            lookup.Url.AbsoluteUri, WtoPublisher, "", lookup.Number, "", retrievedAt) { Details = details }],
            1, 1, SearchScope: WtoCaseScope, HasMore: false);
    }

    internal static SearchPage Icsid(Lookup lookup, byte[] bytes, DateTimeOffset retrievedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var record = html.QuerySelector(".case__detail") ?? throw Changed();
        var heading = Compact(record.QuerySelector("h1")?.TextContent ?? "");
        var proceedings = record.QuerySelector("#proceeding .proceedingcaseproceedings") ?? throw Changed();
        var original = OriginalProceeding(proceedings);
        if (!heading.EndsWith($"(ICSID Case No. {lookup.Number})", StringComparison.OrdinalIgnoreCase) ||
            !TryEnglishDate(FirstField(original, "Date Registered:"), out var date))
            throw Changed();

        return lookup.IsAward ? IcsidAwards(record, lookup, retrievedAt) : IcsidCase(original, lookup, date, retrievedAt);
    }

    private static SearchPage IcsidCase(IReadOnlyList<IElement> original, Lookup lookup, string registered, DateTimeOffset retrievedAt)
    {
        var details = IcsidDetails(lookup, IcsidCaseScope);
        details["registeredOn"] = registered;
        var status = FirstField(original, "Status of Proceeding:");
        if (status is "Pending" or "Concluded")
        {
            details["proceedingStatus"] = status;
            details["proceedingStatusScope"] = "original-proceeding";
        }
        return new([new SearchDocument($"{IcsidSource}:{lookup.Number}", IcsidSource, $"ICSID {lookup.Number}",
            lookup.Url.AbsoluteUri, IcsidPublisher, "", lookup.Number, "", retrievedAt) { Details = details }],
            1, 1, SearchScope: IcsidCaseScope, HasMore: false);
    }

    private static SearchPage IcsidAwards(IElement record, Lookup lookup, DateTimeOffset retrievedAt)
    {
        var section = record.QuerySelector("#materials") ?? throw Changed();
        var publications = false;
        var documents = new Dictionary<string, SearchDocument>(StringComparer.Ordinal);
        var hasPublicationHeading = false;
        foreach (var element in section.Children)
        {
            if (element.LocalName is "h3" or "h4")
            {
                publications = element.LocalName == "h4" &&
                    Compact(element.TextContent).Equals("Available on the ICSID Website", StringComparison.Ordinal);
                hasPublicationHeading |= publications;
            }
            if (!publications || element.LocalName != "p")
                continue;
            var label = element.QuerySelector("span");
            var award = IcsidAwardHeading().Match(Compact(label?.TextContent ?? ""));
            if (!award.Success || !TryEnglishDate(award.Groups["date"].Value, out var date))
                continue;

            foreach (var anchor in element.QuerySelectorAll("a[href]"))
            {
                if (!Compact(anchor.TextContent).Equals("English (Original)", StringComparison.Ordinal) ||
                    OfficialIcsidPdf(lookup.Url, anchor.GetAttribute("href")) is not { } address)
                    continue;
                var details = IcsidDetails(lookup, IcsidAwardScope);
                details["documentAvailability"] = "publisher-listed-pdf";
                details["documentUrl"] = address.AbsoluteUri;
                var id = $"{IcsidSource}:{lookup.Number}:{address.Segments[^1][..^4]}";
                documents.TryAdd(id, new SearchDocument(id, IcsidSource, $"ICSID {lookup.Number} · Award",
                    address.AbsoluteUri, IcsidPublisher, "", lookup.Number, date, retrievedAt) { Details = details });
            }
        }
        if (!hasPublicationHeading && section.QuerySelector("p a[href]") is not null)
            throw Changed();
        const int maxDocuments = 10;
        return new(documents.Values.OrderByDescending(document => document.DecisionDate, StringComparer.Ordinal)
                .ThenBy(document => document.Id, StringComparer.Ordinal).Take(maxDocuments).ToArray(),
            documents.Count, maxDocuments, SearchScope: IcsidAwardScope, HasMore: documents.Count > maxDocuments);
    }

    private static Dictionary<string, string> IcsidDetails(Lookup lookup, string kind) => new()
    {
        ["documentKind"] = kind,
        ["proof"] = IcsidProof,
        ["caseNumber"] = lookup.Number,
        ["caseUrl"] = lookup.Url.AbsoluteUri,
        ["termsUrl"] = "https://icsid.worldbank.org/about/content/terms-and-conditions"
    };

    private static Uri? OfficialIcsidPdf(Uri origin, string? target) =>
        !string.IsNullOrWhiteSpace(target) && target.Length <= 500 && Uri.TryCreate(origin, target, out var address) &&
        address.Scheme == Uri.UriSchemeHttps && address.IsDefaultPort && address.UserInfo.Length == 0 &&
        address.Query.Length == 0 && address.Fragment.Length == 0 &&
        ((address.IdnHost == IcsidFiles && IcsidAwardsPath().IsMatch(address.AbsolutePath)) ||
         (address.IdnHost == origin.IdnHost && IcsidHostedPath().IsMatch(address.AbsolutePath))) ? address : null;

    private static IReadOnlyList<IElement> OriginalProceeding(IElement proceedings)
    {
        var children = proceedings.Children;
        var firstHeading = children.FirstOrDefault(child => child.LocalName == "h3") ?? throw Changed();
        if (!Compact(firstHeading.TextContent).EndsWith("Original Proceeding", StringComparison.OrdinalIgnoreCase))
            throw Changed();
        return children.SkipWhile(child => child != firstHeading).Skip(1).TakeWhile(child => child.LocalName != "h3").ToArray();
    }

    private static string FirstField(IReadOnlyList<IElement> original, string label) =>
        Compact(original.SelectMany(list => list.QuerySelectorAll("li.row")).FirstOrDefault(row =>
            Compact(row.QuerySelector("label")?.TextContent ?? "") == label)?.QuerySelector(".rightcol")?.TextContent ?? "");

    private static string Meta(IDocument document, string selector) =>
        Compact(document.QuerySelector(selector)?.GetAttribute("content") ?? "");

    internal static bool TryEnglishDate(string value, out string result)
    {
        var valid = DateOnly.TryParseExact(Compact(value), ["d MMMM yyyy", "MMMM d, yyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date.Year is >= 1900 and <= 2200;
        result = valid ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
        return valid;
    }

    [GeneratedRegex(@"\AOn (?<date>[0-9]{1,2} [A-Za-z]+ [0-9]{4}), .{1,150}? requested consultations\b",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex WtoConsultation();

    [GeneratedRegex(@"\AAward(?: of the Tribunal)? \((?<date>[A-Za-z]+ [0-9]{1,2}, [0-9]{4})\)\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex IcsidAwardHeading();

    [GeneratedRegex(@"\A/icsid/ICSIDBLOBS/OnlineAwards/C[0-9]+/DS[0-9]+(?:_[A-Za-z]+)?\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex IcsidAwardsPath();

    [GeneratedRegex(@"\A/sites/default/files/icsid/(?:[a-z0-9_-]+/)*[a-z0-9_-]+\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex IcsidHostedPath();
}
