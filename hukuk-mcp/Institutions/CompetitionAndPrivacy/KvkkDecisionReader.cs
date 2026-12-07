using System.Text;
using AngleSharp.Html.Parser;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static class KvkkDecisionReader
{
    internal static OfficialPublicDocument Read(byte[] bytes, string id, Func<string, string> extractHtml)
    {
        using var html = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        var article = html.QuerySelector(".news__detail-article") ?? throw Unrecognized();
        var title = article.QuerySelector("h2")?.TextContent.Trim() ?? "";
        if (!title.EndsWith("Karar Özeti", StringComparison.OrdinalIgnoreCase)) throw Unrecognized();
        string Cell(string label)
        {
            var rows = article.QuerySelectorAll("tr").Select(r => r.QuerySelectorAll("td")).Where(
                cells => cells.Length == 3 && cells[0].TextContent.Trim() == label).ToArray();
            if (rows.Length != 1) throw Unrecognized();
            return rows[0][2].TextContent.Trim();
        }
        var number = Cell("Karar No");
        var slug = id[(id.IndexOf('/') + 1)..];
        if (number.Replace('/', '-') != slug) throw Unrecognized();
        return new(title, "decision-summary", number, Date(Cell("Karar Tarihi"), ["d/M/yyyy", "d.M.yyyy"]),
            "TUR", "summary", Preview(extractHtml(article.OuterHtml)));
    }
}
