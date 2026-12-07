using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record TurkPatentBulletinPage(IReadOnlyList<IndustryPublicationRow> Rows, int Total, int Pages, bool AllRowsVerified);

internal static partial class TurkPatentPublicationIndex
{
    internal const string ArchiveUrl = "https://" + OfficialBudgetHosts.TurkPatent + "/api/bulletins";
    internal const int PageSize = 10;
    private const string PdfOrigin = "https://" + OfficialBudgetHosts.TurkPatentFiles + "/file/";
    private const string GeographicCategory = "cografi-isaret-ve-geleneksel-urun";
    private const string PatentCategory = "patent-faydali-model";
    private const string NoticeCategory = "ilanen-tebligat";
    private const string AllCategories = "bulletin," + GeographicCategory + "," + NoticeCategory + ",marka," + PatentCategory + ",tasarim";
    private const string LegacyDateProof = "official-archive-publish-at";
    private const int FirstDesignPublicationYear = 1995;
    private static readonly TimeSpan PublisherUtcOffset = TimeSpan.FromHours(3);

    internal static Uri Address(IndustryPublicationQuery selector, SearchFilters filters, int page)
    {
        var category = selector.Series.Key switch
        {
            "bulten" => AllCategories,
            "cografi-isaret" => GeographicCategory,
            "patent" => PatentCategory,
            "tebligat" => NoticeCategory,
            "marka" or "tasarim" => selector.Series.Key,
            _ => throw IndustryPublicationSearchClient.Changed()
        };
        var day = RequestedMonth(selector, filters);
        // Select a date inside the requested month rather than at its timezone boundary.
        var month = day?.ToString("yyyy-MM'-15T12:00:00.000Z'", CultureInfo.InvariantCulture) ?? "";
        var number = Uri.EscapeDataString(selector.Number?.Replace('/', '_') ?? "");
        return new Uri($"{ArchiveUrl}?locale=tr&category={Uri.EscapeDataString(category)}&title={number}" +
            $"&date={Uri.EscapeDataString(month)}&mode=all&page={page.ToString(CultureInfo.InvariantCulture)}");
    }

    private static DateOnly? RequestedMonth(IndustryPublicationQuery selector, SearchFilters filters)
    {
        if (selector.Date is { } exact)
            return exact;
        return SearchRequest.TryDate(filters.From, out var from) && SearchRequest.TryDate(filters.To, out var to) &&
            from.Year == to.Year && from.Month == to.Month ? from : null;
    }

    internal static TurkPatentBulletinPage Read(byte[] bytes, int requestedPage)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            var root = document.RootElement;
            if (root.GetProperty("success").ValueKind != JsonValueKind.True)
                throw IndustryPublicationSearchClient.Changed();
            var payload = root.GetProperty("payload");
            var data = payload.GetProperty("data");
            var returnedPage = payload.GetProperty("page").GetInt32();
            var total = payload.GetProperty("total").GetInt32();
            var pages = payload.GetProperty("pages").GetInt32();
            var pageSize = payload.GetProperty("pageSize").GetInt32();
            var count = data.GetArrayLength();
            if (payload.GetProperty("mode").GetString() != "all" || total < 0 || requestedPage < 1 || returnedPage != requestedPage ||
                pageSize != PageSize || pages < 0 || total > 0 && pages != (total + (long)PageSize - 1) / PageSize ||
                total == 0 && pages > 1 || count > PageSize ||
                count != Math.Clamp(total - (long)(requestedPage - 1) * PageSize, 0, PageSize))
                throw IndustryPublicationSearchClient.Changed();

            var rows = new List<IndustryPublicationRow>();
            foreach (var item in data.EnumerateArray())
            {
                var row = ReadRow(item);
                if (row is not null)
                    rows.Add(row);
            }
            var distinct = rows.DistinctBy(row => (row.Series, row.Number, row.Date, row.Address)).ToArray();
            if (count > 0 && distinct.Length == 0)
                throw IndustryPublicationSearchClient.Changed();
            return new(distinct, total, pages, AllRowsVerified: distinct.Length == count);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw IndustryPublicationSearchClient.Changed();
        }
    }

    private static IndustryPublicationRow? ReadRow(JsonElement item)
    {
        if (item.TryGetProperty("public", out var visible) && visible.ValueKind != JsonValueKind.True ||
            item.TryGetProperty("active", out var active) && active.ValueKind != JsonValueKind.True)
            return null;

        var title = item.GetProperty("meta").GetProperty("description").GetString() ?? "";
        var number = (item.GetProperty("title").GetString() ?? "").Replace('_', '/');
        if (title is { Length: < 4 or > 500 } || !IndustryPublicationQuery.IsNumber(number))
            return null;
        var foldedTitle = SearchText.FoldTurkish(title);
        if (!IssueInTitle().Matches(foldedTitle).Any(match => match.Groups["number"].Value.Replace('_', '/') == number))
            return null;

        var series = item.GetProperty("categories").EnumerateArray().Select(category => category.GetProperty("name").GetString())
            .OfType<string>().Select(IndustryPublicationSeries.BulletinSeries).OfType<string>().Distinct().ToArray();
        var files = item.GetProperty("media");
        if (series is not [var selectedSeries] || files.GetArrayLength() != 1 ||
            !ReadPublishedDate(item.GetProperty("publish_at"), title, foldedTitle, selectedSeries, out var date, out var dateProof))
            return null;
        var file = files[0];
        if (!Guid.TryParseExact(file.GetProperty("slug").GetString(), "D", out var slug) || slug == Guid.Empty ||
            file.TryGetProperty("mime", out var mime) && mime.GetString() != RegulatorDecisionDocument.PdfMediaType)
            return null;

        // The archive omits MIME and byte size. The attributed host and PDF body are verified on any selected download.
        long? length = file.TryGetProperty("size", out var value) && value.TryGetInt64(out var count) && count > 0 ? count : null;
        return new(selectedSeries, number, date, title, new Uri(PdfOrigin + slug.ToString("D")))
        {
            FileSize = length,
            FileType = RegulatorDecisionDocument.PdfMediaType,
            PublicationDateProof = dateProof
        };
    }

    private static bool ReadPublishedDate(JsonElement value, string title, string foldedTitle, string series, out DateOnly date, out string? proof)
    {
        proof = null;
        date = default;
        if (!value.TryGetDateTimeOffset(out var timestamp) || timestamp.Year is < 1899 or > 2201)
            return false;
        date = DateOnly.FromDateTime(timestamp.ToOffset(PublisherUtcOffset).DateTime);
        var written = HeaderDate().Match(title).Groups["date"].Value;
        if (written.Length > 0)
            return IndustryPublicationDate.TryRead(written, out var printedDate) && date == printedDate;
        if (series != "tasarim" || date.Year < FirstDesignPublicationYear || date >= IndustryPublicationSeries.PatentInstitutionRename ||
            !LegacyDesignTitle().IsMatch(foldedTitle))
            return false;

        // Legacy design entries have a dated publisher field and a series title without a printed date.
        proof = LegacyDateProof;
        return true;
    }

    [GeneratedRegex(@"\b(?<date>[0-9]{1,2}(?:[./][0-9]{1,2}[./]|\s+[\p{L}]+\s+)[12][0-9]{3})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HeaderDate();

    [GeneratedRegex(@"\b(?<number>[12][0-9]{3}[/_][0-9]{1,2}|[1-9][0-9]{0,6})\s+sayili\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IssueInTitle();

    [GeneratedRegex(@"\A[1-9][0-9]{0,6}\s+sayili\s+(?:resmi\s+)?endustriyel\s+tasarim(?:lar)?\s+bulteni\.?\s*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LegacyDesignTitle();
}
