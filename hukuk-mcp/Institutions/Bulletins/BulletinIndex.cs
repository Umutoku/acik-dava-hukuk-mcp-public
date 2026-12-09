using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static partial class BulletinIndex
{
    private const string Unverified = "source-changed";
    private const string PdfSelector = "a[href]";
    private const string SpkTitle = ".liste-baslik";
    private const string SpkDate = ".liste-icerik";
    private const string AdvertisingContent = ".__content";
    private const string DocumentsFolder = "/data/";
    private const string InsuranceDocumentsFolder = "/content/CmsFiles/";
    private const string DateFormat = "yyyy-MM-dd";

    internal static BulletinIndexPage Read(byte[] html, Uri directory, SearchRequest input)
    {
        using var index = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(html));
        var host = input.Source switch { BulletinSources.Spk => BulletinSources.SpkHost, BulletinSources.Advertising => BulletinSources.CommerceHost, _ => BulletinSources.InsuranceHost };
        var path = input.Source == BulletinSources.Insurance ? InsuranceDocumentsFolder : DocumentsFolder;
        var container = input.Source == BulletinSources.Advertising ? index.QuerySelector(AdvertisingContent) : index.Body;
        if (container is null)
            throw Changed();
        var links = container.QuerySelectorAll(PdfSelector);
        var matches = new List<BulletinIssue>();
        foreach (var anchor in links)
        {
            var address = PdfAddress(anchor, directory, host, path);
            if (address is null)
                continue;

            var issue = input.Source switch
            {
                BulletinSources.Spk => ReadSpk(anchor, address, input.Query),
                BulletinSources.Advertising => ReadAdvertising(anchor, address, input.Query),
                _ => ReadInsurance(anchor, address, input.Query, input.Filters.BulletinSeries == BulletinSources.Journal)
            };
            if (issue is not null)
                matches.Add(issue);
        }
        var unique = matches.DistinctBy(candidate => candidate.Address.AbsoluteUri).ToArray();
        if (unique.Length > 1)
            throw Changed();
        var hasMore = unique.Length == 0 && input.Source == BulletinSources.Spk && input.Page < SearchRequest.MaximumPage &&
            HasNextSpkPage(links, directory, BulletinSources.Directory(input with { Page = input.Page + 1 }));
        return new(unique.SingleOrDefault(), hasMore);
    }

    private static bool HasNextSpkPage(IEnumerable<IElement> links, Uri directory, Uri nextPage) =>
        links.Any(link => Uri.TryCreate(directory, link.GetAttribute("href"), out var address) &&
            address.AbsoluteUri == nextPage.AbsoluteUri);

    private static Uri? PdfAddress(IElement anchor, Uri directory, string host, string path)
    {
        if (!Uri.TryCreate(directory, anchor.GetAttribute("href"), out var address) || address.Scheme != Uri.UriSchemeHttps ||
            address.IdnHost != host && !(host == BulletinSources.CommerceHost && address.IdnHost == BulletinSources.CommerceAlias) ||
            !address.IsDefaultPort || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0 ||
            !address.AbsolutePath.StartsWith(path, StringComparison.Ordinal) || !address.AbsolutePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return null;
        return address;
    }

    private static BulletinIssue? ReadSpk(IElement anchor, Uri address, string issue)
    {
        var title = BulletinText.Normalize(anchor.QuerySelector(SpkTitle)?.TextContent);
        if (SpkLabel().Match(title).Groups["issue"].Value != issue)
            return null;
        var date = TurkishDate().Match(BulletinText.Normalize(anchor.QuerySelector(SpkDate)?.TextContent)).Value;
        return new(address, title, date.Length > 0 ? ParseDate(date) : null);
    }

    private static BulletinIssue? ReadAdvertising(IElement anchor, Uri address, string issue)
    {
        var meeting = AdvertisingIssue().Match(BulletinText.Normalize(AdvertisingLabel(anchor)));
        return meeting.Success && meeting.Groups["issue"].Value == issue
            ? new(address, Title(ResearchMessages.AdvertisingBulletinTitle, issue), ParseDate(meeting.Groups["date"].Value))
            : null;
    }

    private static BulletinIssue? ReadInsurance(IElement anchor, Uri address, string issue, bool journal)
    {
        var label = BulletinText.Normalize(anchor.TextContent);
        var labelMatch = (journal ? JournalLabel() : NewsletterLabel()).Match(label);
        var filename = (journal ? JournalFile() : NewsletterFile()).Match(Path.GetFileName(address.AbsolutePath));
        return labelMatch.Groups["issue"].Value == issue || !labelMatch.Success && filename.Groups["issue"].Value == issue
            ? new(address, Title(journal ? ResearchMessages.InsuranceJournalTitle : ResearchMessages.InsuranceBulletinTitle, issue), null)
            : null;
    }

    private static string AdvertisingLabel(IElement anchor)
    {
        var context = new List<string> { anchor.TextContent };
        for (var node = anchor.PreviousSibling; node is not null && context.Count < 6; node = node.PreviousSibling)
        {
            if (node is IElement { LocalName: "br" or "a" })
                break;
            context.Insert(0, node.TextContent ?? "");
        }
        return string.Join(" ", context);
    }

    private static string? ParseDate(string date) =>
        DateOnly.TryParseExact(date, ["d MMMM yyyy", "d.M.yyyy"], BulletinText.Turkish, DateTimeStyles.AllowWhiteSpaces, out var parsed)
            ? parsed.ToString(DateFormat, CultureInfo.InvariantCulture) : null;
    private static string Title(string resource, string issue) => string.Format(BulletinText.Turkish, ResearchMessages.Get(resource), issue);
    private static ResearchFailure Changed() => new(Unverified, ResearchMessages.Get(ResearchMessages.InstitutionBulletinResponse));

    [GeneratedRegex(@"Bülten\s+No\s*:\s*(?<issue>20[0-9]{2}/[1-9][0-9]{0,3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SpkLabel();
    [GeneratedRegex(@"\d{1,2}\s+\p{L}+\s+20\d{2}")]
    private static partial Regex TurkishDate();
    [GeneratedRegex(@"(?<date>\d{1,2}(?:\s+\p{L}+\s+|\.\d{1,2}\.)20\d{2})\s+tarihli\s+(?<issue>\d+)\s+sayılı\s+reklam\s+kurulu", RegexOptions.IgnoreCase)]
    private static partial Regex AdvertisingIssue();
    [GeneratedRegex(@"Hakem\s+Karar\s+Dergisi\s+(?<issue>\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex JournalLabel();
    [GeneratedRegex(@"\bE[- ]Bülten\s+(?<issue>\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NewsletterLabel();
    [GeneratedRegex(@"\Akarardrgs(?<issue>\d+)\.pdf\z", RegexOptions.IgnoreCase)]
    private static partial Regex JournalFile();
    [GeneratedRegex(@"\Abulten(?<issue>\d+)\.pdf\z", RegexOptions.IgnoreCase)]
    private static partial Regex NewsletterFile();
}

internal sealed record BulletinIssue(Uri Address, string Title, string? Date);
internal sealed record BulletinIndexPage(BulletinIssue? Issue, bool HasMore);
