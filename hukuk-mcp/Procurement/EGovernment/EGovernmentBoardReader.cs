using System.Globalization;
using System.Security.Cryptography;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal static class EGovernmentBoardReader
{
    private const string DecisionField = "kararNo";
    private const string YearField = "kararYili";
    private const string NonceField = "token";
    private const string ResultTable = "table.resultTable[summary='Karar Bilgileri']";
    private const string Service = "section.serviceContainer";
    private static readonly string[] Columns = ["Karar No", "Karar Tarihi", "İdare", "Başvuru Sahibi", "İhale", "Detay"];

    internal static FormUrlEncodedContent FormContent(byte[] html, Uri submit, string decision)
    {
        using var document = Parse(html);
        var form = document.QuerySelector($"{Service} form[action='{submit.PathAndQuery}'][method=post]");
        var year = decision[..4];
        if (form?.QuerySelector($"input[name='{DecisionField}'][type=text]") is null ||
            form.QuerySelector($"select[name='{YearField}'] option[value='{year}']") is null ||
            form.QuerySelectorAll($"input[name='{NonceField}'][type=hidden]") is not [var token] ||
            token.GetAttribute("value") is not { Length: > 0 and <= 512 } nonce || nonce.Any(char.IsControl))
            throw Changed();

        return new FormUrlEncodedContent([
            new(DecisionField, decision), new(YearField, year), new(NonceField, nonce),
            new("baslangicTarihi", ""), new("bitisTarihi", ""), new("resmiGazeteSayisi", ""),
            new("resmiGazeteTarihi", ""), new("sikayetci", ""), new("ihaleYapanIdare", ""), new("basvuruKonusuIhale", "")]);
    }

    internal static SearchPage Read(byte[] html, string decision, DateTimeOffset observed, CancellationToken cancellation)
    {
        using var document = Parse(html);
        cancellation.ThrowIfCancellationRequested();
        var scope = document.QuerySelector(Service) ?? throw Changed();
        const string source = ProcurementSources.Decisions;
        // The service can return an empty container even when the exact decision exists.
        if (scope.QuerySelectorAll(ResultTable) is not [var table] ||
            table.Closest("[hidden], [aria-hidden='true']") is not null ||
            !table.QuerySelectorAll("thead th").Select(Content).SequenceEqual(Columns) ||
            table.QuerySelectorAll("tbody tr") is not [var row] ||
            row.Children is not [var number, var date, var authority, _, _, _] ||
            row.Children.Any(cell => cell.LocalName != "td") || Content(number) != decision ||
            !DateOnly.TryParseExact(Content(date), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ||
            Content(authority) is not { Length: > 0 and <= 350 } purchaser)
            throw Changed();

        // Only the decision number, date and public purchasing authority are retained.
        var details = new Dictionary<string, string>
        {
            ["publisherRoute"] = "e-devlet",
            ["idareAdi"] = purchaser,
            ["linkScope"] = "portal-search"
        };
        var digest = Convert.ToHexStringLower(SHA256.HashData(html));
        var record = new SearchDocument($"{source}:edevlet:{decision}", source, decision, ProcurementSources.EGovernmentBoardPortal,
            purchaser, "", decision, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), observed, digest) { Details = details };
        return new SearchPage([record], 1, 1, SearchScope: source, HasMore: false);
    }

    private static IHtmlDocument Parse(byte[] html)
    {
        using var stream = new MemoryStream(html, writable: false);
        return new HtmlParser().ParseDocument(stream);
    }

    private static string Content(IElement element) => RegulatorPublicationMarkup.Compact(element.TextContent);

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.ProcurementResponse));
}
