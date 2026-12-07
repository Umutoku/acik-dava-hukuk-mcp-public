using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.PublicInstitutionPublications;

namespace AcikDava.HukukMcp;

internal sealed record InstitutionPublication(string Number, string Title, Uri Url, string Kind,
    string Date = "", string DateMeaning = "", string Excerpt = "");

internal static partial class PublicInstitutionPublicationReader
{
    private const string AssistanceNumber = "69/2";
    private const string MigrationNumber = "2014/6883";
    private const string MigrationIssue = "29153";
    private const string MigrationPublicationDate = "2014-10-22";
    private const string CircularYear = "2026";
    private const string CommerceDocuments = "ticaret.gov.tr";

    internal static InstitutionPublication[] Read(string source, PublicationDirectory directory, byte[] bytes)
    {
        var address = new Uri(directory.Url);
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var rows = source switch
        {
            JudicialAssistance => ReadAssistance(document, directory.Heading, address),
            WorkPermit => ReadCriteria(document, directory.Heading, address),
            Migration => ReadMigration(document, directory.Heading, address),
            Customs => ReadCustoms(document, directory.Heading, address),
            _ => throw Changed()
        };
        if (rows.Length == 0 || rows.DistinctBy(row => row.Number).Count() != rows.Length)
            throw Changed();
        return rows;
    }

    private static InstitutionPublication[] ReadAssistance(IDocument document, string heading, Uri directory)
    {
        if (!document.QuerySelectorAll(".sayfa-baslik").Any(element => CaptionIncludes(Clean(element), heading)))
            throw Changed();
        var main = document.QuerySelectorAll(".document-baslik a[href]")
            .Where(link => CaptionIncludes(Clean(link), "Ana Metin")).ToArray();
        if (main is not [var circular])
            throw Changed();
        var entries = new List<InstitutionPublication> { ReadLink(circular, AssistanceNumber, "judicial-assistance-circular") };
        foreach (var link in document.QuerySelectorAll(".document-baslik a[href]"))
        {
            var match = AnnexNumber().Match(Clean(link));
            if (match.Success)
                entries.Add(ReadLink(link, $"{AssistanceNumber} EK-{match.Groups[1].Value}", "judicial-assistance-annex"));
        }
        return entries.ToArray();

        InstitutionPublication ReadLink(IElement link, string number, string kind)
        {
            var address = DocumentUrl(directory, link.GetAttribute("href"), directory.Host, "/Resimler/SayfaDokuman/");
            return new(number, Clean(link), address, kind);
        }
    }

    private static InstitutionPublication[] ReadCriteria(IDocument document, string heading, Uri address)
    {
        if (!document.QuerySelectorAll("h1").Any(node => Clean(node) == heading))
            throw Changed();
        var rows = new List<InstitutionPublication>();
        foreach (var section in document.QuerySelectorAll(".accordion-content-wrapper"))
        {
            var category = "";
            foreach (var block in section.QuerySelectorAll(".accordion-body"))
            {
                var content = Clean(block);
                if (block.QuerySelector("strong") is { } label && content == Clean(label) && CriterionSection().IsMatch(content))
                {
                    category = content;
                    continue;
                }
                var match = CriterionNumber().Match(content);
                if (category.Length == 0 || !match.Success)
                    continue;
                var date = EffectiveDate().Match(content);
                rows.Add(new($"{category} / {match.Groups[1].Value}", category, address, "work-permit-criterion",
                    date.Success ? Date(date.Groups[1].Value) : "", date.Success ? "explicit-effective-date" : "",
                    content.Length <= 540 ? content : content[..540]));
            }
        }
        return rows.ToArray();
    }

    private static InstitutionPublication[] ReadMigration(IDocument document, string heading, Uri address)
    {
        var body = Clean(document.Body);
        if (!CaptionIncludes(body, heading) || !body.Contains(MigrationNumber, StringComparison.Ordinal) ||
            !body.Contains(MigrationIssue, StringComparison.Ordinal) || !CaptionIncludes(body, "22 Ekim 2014"))
            throw Changed();
        return [new(MigrationNumber, heading, address, "original-gazette-regulation",
            MigrationPublicationDate, "gazette-publication-date")];
    }

    private static InstitutionPublication[] ReadCustoms(IDocument document, string heading, Uri address)
    {
        var matches = document.QuerySelectorAll("table").Where(table => table.QuerySelectorAll("tr").FirstOrDefault() is { } header &&
            header.QuerySelectorAll("td, th").Select(Clean).Take(3).ToArray() is [var title, "Sayı No", "Tarihi"] &&
            title == heading).ToArray();
        if (matches is not [var index])
            throw Changed();
        var publications = new List<InstitutionPublication>();
        foreach (var row in index.QuerySelectorAll("tr").Skip(1))
        {
            if (row.QuerySelectorAll("td").ToArray() is not [var title, var number, var day, var links])
                continue;
            var code = Clean(number);
            if (!CircularNumber().IsMatch(code) || !code.StartsWith(CircularYear + "/", StringComparison.Ordinal) ||
                Clean(title).Length == 0 ||
                links.QuerySelectorAll("a[href]").Where(link => Clean(link) == "Detay").ToArray() is not [var link])
                throw Changed();
            var validDate = RegulatorPublicationMarkup.TryDay(Clean(day), out var calendarDate);
            publications.Add(new(code, Clean(title), DocumentUrl(address, link.GetAttribute("href"), CommerceDocuments, "/data/"),
                "customs-circular", validDate ? calendarDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "",
                validDate ? "circular-date" : "unverified-circular-date"));
        }
        return publications.ToArray();
    }

    private static Uri DocumentUrl(Uri origin, string? href, string host, string prefix)
    {
        if (string.IsNullOrWhiteSpace(href) || !Uri.TryCreate(origin, href, out var address) ||
            address.Scheme != Uri.UriSchemeHttps || address.IdnHost != host || !address.IsDefaultPort ||
            address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0 ||
            !address.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal))
            throw Changed();
        var path = Uri.UnescapeDataString(address.AbsolutePath);
        if (path.Any(char.IsControl) || path.Contains('\\') ||
            Path.GetExtension(path).ToLowerInvariant() is not (".pdf" or ".doc" or ".docx"))
            throw Changed();
        return address;
    }

    private static string Date(string value) => DateOnly.TryParseExact(value, ["d.M.yyyy", "dd.MM.yyyy"],
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        : throw Changed();

    private static string Clean(IElement? element) => RegulatorPublicationMarkup.Compact(element?.TextContent ?? "");

    private static bool CaptionIncludes(string text, string phrase) =>
        SearchText.FoldTurkish(text).Contains(SearchText.FoldTurkish(phrase), StringComparison.Ordinal);

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.PublicInstitutionPublicationChanged));

    [GeneratedRegex(@"\AEK-([1-9][0-9]*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AnnexNumber();

    [GeneratedRegex(@"\A[1-9][0-9]*\.\s+\D", RegexOptions.CultureInvariant)]
    private static partial Regex CriterionSection();

    [GeneratedRegex(@"\A([1-9][0-9]*\.[1-9][0-9]*)\.\s", RegexOptions.CultureInvariant)]
    private static partial Regex CriterionNumber();

    [GeneratedRegex(@"\(([0-9]{2}\.[0-9]{2}\.[0-9]{4}) tarihi itibarıyla yürürlüktedir\.\)", RegexOptions.CultureInvariant)]
    private static partial Regex EffectiveDate();

    [GeneratedRegex(@"\A[0-9]{4}/[1-9][0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex CircularNumber();
}
