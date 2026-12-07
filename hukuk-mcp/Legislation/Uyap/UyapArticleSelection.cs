using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class UyapArticleSelection
{
    private const int MaximumFragment = 8_000;
    private const int PhraseExcerpt = 1_000;
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    internal static IReadOnlyList<UyapArticleNode> SelectNodes(UyapStatuteTree tree, UyapStatuteRequest request)
    {
        if (request.ArticleFrom is null)
            return tree.Articles;
        if (request.ArticleTo is null)
            return [SelectNode(request.ArticleFrom)];

        _ = UyapStatuteRequest.TryStandardNumber(request.ArticleFrom, out var start);
        _ = UyapStatuteRequest.TryStandardNumber(request.ArticleTo, out var end);
        return Enumerable.Range(start, end - start + 1)
            .Select(number => SelectNode("madde " + number.ToString(CultureInfo.InvariantCulture))).ToArray();

        UyapArticleNode SelectNode(string address)
        {
            var candidates = tree.Articles.Where(article => article.Address == address).Take(2).ToArray();
            return candidates.Length == 1 ? candidates[0] : throw UyapStatuteClient.UnverifiedBoundary();
        }
    }

    internal static (IReadOnlyList<(UyapArticleNode Node, UyapArticleFragment Fragment)> Fragments, bool Incomplete) SelectFragments(
        UyapStatuteText document, IReadOnlyList<UyapArticleNode> articles, UyapStatuteRequest request, CancellationToken token)
    {
        var fragments = new List<(UyapArticleNode, UyapArticleFragment)>();
        var incomplete = false;
        foreach (var article in articles)
        {
            token.ThrowIfCancellationRequested();
            var fragment = SelectBody(document, article, request, out var unavailable);
            incomplete |= unavailable;
            if (fragment is not null)
                fragments.Add((article, fragment));
        }
        return (fragments, incomplete);
    }

    internal static UyapArticleFragment? SelectBody(
        UyapStatuteText document, UyapArticleNode article, UyapStatuteRequest request, out bool unavailable)
    {
        if (!document.Articles.TryGetValue(article.Address, out var body) || body.Count == 0)
        {
            unavailable = true;
            if (request.ArticleFrom is null)
                return null;
            throw UyapStatuteClient.UnverifiedBoundary();
        }
        unavailable = false;

        var selected = body;
        string? paragraphBasis = null;
        if (request.Paragraph is { } paragraph)
        {
            (selected, paragraphBasis) = SelectParagraph(body, paragraph);
        }
        if (request.Clause is { } clause)
            selected = SelectClause(selected, clause);

        var text = string.Join("\n", selected.Select(line => line.Text));
        var matching = request.DocumentText is { } phrase ? UyapStatuteText.FindPhrase(text.Replace('\n', ' '), phrase) : 0;
        if (matching < 0)
            return null;
        var start = request.DocumentText is null ? 0 : Math.Max(0, matching - 200);
        if (start > 0 && start < text.Length && char.IsLowSurrogate(text[start]))
            start--;
        var max = request.DocumentText is null ? MaximumFragment : PhraseExcerpt;
        var end = Math.Min(text.Length, start + max);
        if (end < text.Length && char.IsLowSurrogate(text[end]))
            end--;
        return new(text[start..end], paragraphBasis, start > 0 || end < text.Length);
    }

    private static (IReadOnlyList<UyapTextBlock> Blocks, string Basis) SelectParagraph(IReadOnlyList<UyapTextBlock> body, int wanted)
    {
        var markers = body.Select((block, index) => (Index: index, Match: NumberedParagraph().Match(block.Text)))
            .Where(item => item.Match.Success).ToArray();
        if (markers.Length > 0)
        {
            var matching = Array.FindAll(markers, marker => marker.Match.Groups["number"].Value ==
                wanted.ToString(CultureInfo.InvariantCulture));
            if (matching.Length != 1)
                throw UyapStatuteClient.UnverifiedBoundary();
            var start = matching[0].Index;
            var end = markers.Where(marker => marker.Index > start).Select(marker => marker.Index).DefaultIfEmpty(body.Count).First();
            return (body.Skip(start).Take(end - start).ToArray(), "printed-number");
        }

        if (body.Any(block => !block.Paragraph || block.Caption))
            throw UyapStatuteClient.UnverifiedBoundary();
        var starts = body.Select((block, index) => (block, index)).Where(pair => !ClauseMarker().IsMatch(pair.block.Text))
            .Select(pair => pair.index).ToArray();
        if (wanted < 1 || wanted > starts.Length || starts[0] != 0)
            throw UyapStatuteClient.UnverifiedBoundary();
        var first = starts[wanted - 1];
        var next = wanted < starts.Length ? starts[wanted] : body.Count;
        return (body.Skip(first).Take(next - first).ToArray(), "html-paragraph");
    }

    private static IReadOnlyList<UyapTextBlock> SelectClause(IReadOnlyList<UyapTextBlock> paragraph, string clause)
    {
        var markers = paragraph.Select((block, index) => (Index: index, Match: ClauseMarker().Match(block.Text)))
            .Where(item => item.Match.Success).ToArray();
        var matches = markers.Where(marker => marker.Match.Groups["letter"].Value.ToLower(Turkish) == clause).ToArray();
        if (matches.Length != 1)
            throw UyapStatuteClient.UnverifiedBoundary();

        var start = matches[0].Index;
        var end = markers.Where(marker => marker.Index > start).Select(marker => marker.Index).DefaultIfEmpty(paragraph.Count).First();
        var bound = paragraph.Skip(start).Take(end - start).TakeWhile(block => !NumberedParagraph().IsMatch(block.Text)).ToArray();
        return bound.Length > 0 ? bound : throw UyapStatuteClient.UnverifiedBoundary();
    }

    [GeneratedRegex(@"^\((?<number>[1-9][0-9]{0,2})\)[ ]*", RegexOptions.CultureInvariant)]
    private static partial Regex NumberedParagraph();
    [GeneratedRegex(@"^(?<letter>[a-zçğıöşü])\)[ ]*\S", RegexOptions.CultureInvariant)]
    private static partial Regex ClauseMarker();
}

internal sealed record UyapArticleFragment(string Text, string? ParagraphBasis, bool Excerpt);
