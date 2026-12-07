using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using static AcikDava.HukukMcp.ParliamentRecords;

namespace AcikDava.HukukMcp;

internal static partial class ParliamentRationaleEvidence
{
    private const string Parliament = LegislativeSources.Parliament;
    internal const string BillPath = "/Yasama/KanunTeklifi/";
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static SearchDocument ReadProposal(byte[] html, string id, string source, TimeProvider clock)
    {
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(html));
        var cells = document.QuerySelectorAll("tr").Select(row => row.QuerySelectorAll("td")).Where(row => row.Length == 2).ToArray();
        string ReadCell(string label) => Clean(cells.FirstOrDefault(row => Clean(row[0].TextContent) == label)?[1].TextContent);
        var title = ReadCell("Teklifin Başlığı");
        var docket = ReadCell("Esas Numarası").Replace(" ", "", StringComparison.Ordinal);
        if (title.Length == 0)
            throw Changed();
        var pdfUrl = document.QuerySelectorAll("a[href]").FirstOrDefault(link => Clean(link.TextContent) == "Kanun Teklifinin Metni")?.GetAttribute("href");
        if (pdfUrl is null)
            throw new ResearchFailure("not-found", "Teklif kaydında resmî teklif PDF’i bulunamadı.");
        if (!OfficialBillPdf().IsMatch(pdfUrl))
            throw Changed();
        var details = new Dictionary<string, string> { ["proposalUrl"] = Parliament + BillPath + id };
        var record = Record(source, id, title, pdfUrl, docket, Date(ReadCell("Başkanlığa Geliş Tarihi"), "d/M/yyyy"), details, clock);
        return record;
    }

    internal static SearchPage ReadText(byte[] bytes, SearchDocument record, SearchRequest input, CancellationToken token)
    {
        string extracted;
        try
        {
            extracted = DocumentText.Pdf(bytes, token, addPageMarkers: true).Text;
        }
        catch (Exception error) when (error is not (OperationCanceledException or OutOfMemoryException))
        {
            return UnverifiedRationale(record);
        }
        var rationale = RationaleHeading().Match(extracted);
        if (!rationale.Success)
        {
            return UnverifiedRationale(record);
        }
        var nextText = ProposalHeading().Match(extracted, rationale.Index + rationale.Length);
        if (!nextText.Success || Regex.IsMatch(extracted[rationale.Index..nextText.Index], @"\[Sayfa \d+\]\s*\[Sayfa \d+\]"))
            return UnverifiedRationale(record);
        var section = extracted[rationale.Index..nextText.Index].TrimEnd();
        var term = input.Filters.RationaleText?.Trim();
        var match = term is null ? 0 : Turkish.CompareInfo.IndexOf(section, term, CompareOptions.IgnoreCase);
        if (match < 0)
            return new SearchPage([], 0, 1, SearchScope: input.Source);
        var start = Math.Max(0, match - 300);
        var marker = Regex.Match(extracted[..(rationale.Index + match)], @"\[Sayfa (\d+)\]", RegexOptions.RightToLeft);
        if (marker.Success)
        {
            var details = new Dictionary<string, string>(record.Details!) { ["page"] = marker.Groups[1].Value };
            record = record with { Details = details };
        }
        return new SearchPage([record with { State = "rationale-excerpt", Text = section.Substring(start, Math.Min(1500, section.Length - start)),
            Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)) }], 1, 1, SearchScope: input.Source);
    }

    private static SearchPage UnverifiedRationale(SearchDocument record) =>
        new([record with { State = "rationale-text-unverified" }], 1, 1, SearchScope: record.Source);

    [GeneratedRegex(@"\Ahttps://cdn\.tbmm\.gov\.tr/KKBSPublicFile/D[0-9]{1,2}/Y[0-9]{1,2}/T2/WebOnergeMetni/[a-fA-F0-9-]{36}\.pdf\z")]
    private static partial Regex OfficialBillPdf();
    [GeneratedRegex(@"(?im)^\s*(?:GENEL|MADDE)\s+GEREK[ÇC]E(?:LER[İI])?\s*$")]
    private static partial Regex RationaleHeading();
    [GeneratedRegex(@"(?im)^\s*MADDE\s+1\s*[-–]\s*(?:\(1\)|(?!Madde\s+ile\b)Bu\s+Kanunun)")]
    private static partial Regex ProposalHeading();
}
