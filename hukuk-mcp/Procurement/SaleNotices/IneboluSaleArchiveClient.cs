using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class IneboluSaleArchiveClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Source = "inebolu-sale-archive";
    internal const string Host = "inebolu.adalet.gov.tr";
    private const string Publisher = "İnebolu Adliyesi Satış Memurluğu";
    private const string AttachmentHost = "rayp.adalet.gov.tr";
    private const string AttachmentPath = "/resimler/157/dosya/";
    private const int MaximumBytes = 1024 * 1024;

    internal static (string Year, string Number)? Locator(string query)
    {
        var match = Query().Match(query);
        return match.Success ? (match.Groups["year"].Value, match.Groups["number"].Value) : null;
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        var locator = Locator(request.Query) ?? throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.IneboluSaleQuery));
        var address = new Uri($"https://{Host}/Arsiv/duyuru-{locator.Year}");
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Accept.ParseAdd(ProcurementSources.Html);
        var bytes = await transport.Fetch(message, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        return Read(bytes, address, locator.Year, locator.Number, clock.GetUtcNow());
    }

    internal static SearchPage Read(byte[] bytes, Uri archive, string year, string number, DateTimeOffset observedAt)
    {
        using var html = RegulatorPublicationMarkup.Parse(bytes);
        var matches = html.QuerySelectorAll("a[href]")
            .Select(anchor => (anchor, label: NoticeLabel().Match(SearchText.FoldTurkish(RegulatorPublicationMarkup.Compact(anchor.TextContent)))))
            .Where(row => row.label.Success && row.label.Groups["number"].Value == number).Take(2).ToArray();
        if (matches.Length == 0)
            return new([], 0, 1, SearchScope: Source, TotalKnown: false, HasMore: false,
                IncompleteReason: ResearchMessages.Get(ResearchMessages.IneboluSaleCoverage));
        if (matches is not [var row] || !DateOnly.TryParseExact(row.label.Groups["date"].Value, "d.M.yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var published) || published.Year.ToString("D4", CultureInfo.InvariantCulture) != year ||
            !Uri.TryCreate(row.anchor.GetAttribute("href"), UriKind.Absolute, out var link) ||
            !IsOfficialAttachment(link, number, published))
            throw Changed();

        var immovable = row.label.Groups["kind"].Value == "tasinmazin";
        var kind = immovable ? "immovable" : "movable";
        var label = immovable ? ResearchMessages.IneboluSaleImmovableLabel : ResearchMessages.IneboluSaleMovableLabel;
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-courthouse-archive-index",
            ["archiveUrl"] = archive.AbsoluteUri,
            ["publicationDate"] = published.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["documentKind"] = "historical-auction-notice",
            ["propertyKind"] = kind
        };
        var result = new SearchDocument($"{Source}:{year}:{number}", Source, $"{ResearchMessages.Get(label)} · {number}",
            link.AbsoluteUri, Publisher, "", number, "", observedAt) { Details = details };
        return new([result], 1, 1, SearchScope: Source, HasMore: false);
    }

    private static bool IsOfficialAttachment(Uri link, string number, DateOnly published)
    {
        if (link.Scheme != Uri.UriSchemeHttps || link.IdnHost != AttachmentHost || !link.IsDefaultPort ||
            link.UserInfo.Length != 0 || link.Query.Length != 0 || link.Fragment.Length != 0 ||
            !link.AbsolutePath.StartsWith(AttachmentPath, StringComparison.OrdinalIgnoreCase))
            return false;

        var file = link.AbsolutePath[AttachmentPath.Length..];
        var reference = number.Replace('/', '-');
        if (AttachmentName().Match(file).Groups["number"].Value == reference)
            return true;
        if (!file.StartsWith(reference, StringComparison.Ordinal))
            return false;

        // On older rows the date follows the case number without a separator.
        var legacy = LegacyAttachmentSuffix().Match(file[reference.Length..]);
        return legacy.Success && DateOnly.TryParseExact(legacy.Groups["date"].Value, "dd-MM-yyyy", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var attachmentDate) && attachmentDate == published;
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));

    [GeneratedRegex(@"\A(?<year>202[0-2]) *\| *(?<number>20[0-9]{2}/[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Query();

    [GeneratedRegex(@"\A(?<date>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s*inebolu satis memurlugu\s+(?<number>20[0-9]{2}/[1-9][0-9]{0,5})\s+satis\s+(?<kind>tasinmazin|tasinirin)\s+acik artirma ilani\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex NoticeLabel();

    [GeneratedRegex(@"\A(?<number>20[0-9]{2}-[1-9][0-9]{0,5})-satis[a-z0-9-]{0,70}\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex AttachmentName();

    [GeneratedRegex(@"\A(?:ilanudf)?(?<date>[0-9]{2}-[0-9]{2}-[0-9]{4})(?:[01]?[0-9]|2[0-3])-[0-5][0-9](?:-[ap]m)?\.pdf\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LegacyAttachmentSuffix();
}
