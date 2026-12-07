using System.Text.RegularExpressions;
using AngleSharp.Dom;
using static AcikDava.HukukMcp.BoardDecisionRoutes;

namespace AcikDava.HukukMcp;

internal static partial class BoardPublicEthicsIndex
{
    internal static BoardDecisionIndex Read(byte[] bytes, Uri index, string series)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        var main = document.QuerySelector("main#content") ?? throw BoardDecisionSearchClient.Changed();
        var violation = series == EthicsViolation;
        if (Flat(main.QuerySelector("h1")) != (violation ? "Etik İhlal Kararları" : "İlke Kararları"))
            throw BoardDecisionSearchClient.Changed();

        var incomplete = false;
        var entries = new List<BoardDecisionEntry>();
        foreach (var row in main.QuerySelectorAll(violation ? ".card-container" : ".entry.themeform li"))
        {
            var anchor = row.QuerySelector("a[href]");
            var title = Flat(violation ? row.QuerySelector(".document-content p") : row);
            var number = violation ? row.QuerySelector("._df_thumb")?.GetAttribute("data-title") ?? "" :
                PrincipleNumber().Match(SearchText.FoldTurkish(Flat(anchor))).Groups["number"].Value;
            var documentAddress = anchor is null ? null : Attachment(index, anchor, series);
            if (title.Length == 0 || title.Length > 3000 || !Number().IsMatch(number) || documentAddress is null)
            {
                incomplete = true;
                continue;
            }
            var date = violation ? "" : PrincipleDate(document, number);
            entries.Add(new(documentAddress, number, title, number, date,
                Keywords: violation ? Flat(row.QuerySelector(".documentKeywords-content p")) : ""));
        }
        if (entries.Count is 0 or > 160 || entries.Select(row => row.Key).Distinct().Count() != entries.Count)
            throw BoardDecisionSearchClient.Changed();
        return new(entries, Incomplete: incomplete);
    }

    internal static bool IsNumber(string value) => Number().IsMatch(value);

    private static string PrincipleDate(IParentNode document, string number)
    {
        var candidates = document.QuerySelectorAll(".sidebar a[href^='/icerikler/']")
            .Select(anchor => DatedPrinciple().Match(SearchText.FoldTurkish(Flat(anchor))))
            .Where(match => match.Success && match.Groups["number"].Value == number)
            .Select(match => BoardBroadcastDecisionIndex.IsoDate(match.Groups["date"].Value))
            .Where(date => date.Length > 0).Distinct().ToArray();
        return candidates is [var date] ? date : "";
    }

    private static string Flat(IElement? value) => RegulatorPublicationMarkup.Compact(value?.TextContent ?? "");

    [GeneratedRegex(@"\A[0-9]{4}/[0-9]{1,8}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Number();

    [GeneratedRegex(@"\A(?<number>[0-9]{4}/[0-9]{1,8})\s+sayili\s+ilke\s+karari\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PrincipleNumber();

    [GeneratedRegex(@"\A(?<date>[0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})\s+tarihli\s+ve\s+(?<number>[0-9]{4}/[0-9]{1,8})\s+sayili\s+ilke\s+karari\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DatedPrinciple();
}
