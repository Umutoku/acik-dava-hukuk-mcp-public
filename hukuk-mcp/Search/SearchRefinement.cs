using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class SearchRefinement
{
    private const string ApprovalFlag = "--approve-search";
    private const string DraftStatus = "preview";
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    internal static object Preview(SearchBatchInput batch, OfficialSourceGuidance? guidance = null)
    {
        if (batch.Mode == SearchBatchInput.ExpandMode)
            return SearchExpansion.Preview(batch, guidance);

        var changes = batch.Searches.Select(before =>
        {
            var after = Refine(before, batch.Focus, batch.Mode);
            return (Before: before, After: after, Changed: before != after);
        }).ToArray();
        return new
        {
            status = DraftStatus,
            networkRequested = false,
            message = ResearchMessages.Get(ResearchMessages.SearchRefinementPreview),
            changes = changes.Select(change => new
            {
                before = SearchBatchInput.ToWire(change.Before), after = SearchBatchInput.ToWire(change.After), change.Changed
            }),
            arguments = SearchBatchInput.ToBatchWire(changes.Select(change => change.After), batch.MaxPages),
            localApprovalArgs = changes.Where(change => change.Changed)
                .SelectMany(change => new[] { ApprovalFlag, SearchBatchInput.ToWire(change.After).GetRawText() })
        };
    }

    internal static SearchRequest Refine(SearchRequest before, string? focus, string mode)
    {
        SearchRequest candidate;
        if (BulletinSources.Supports(before.Source))
        {
            var text = RevisedText(before.Filters.BulletinText, focus, mode);
            candidate = before with { Filters = before.Filters with { BulletinText = text } };
        }
        else if (before.Source == "tbmm-gerekce")
        {
            var text = RevisedText(before.Filters.RationaleText, focus, mode);
            candidate = before with { Filters = before.Filters with { RationaleText = text } };
        }
        else if (CanRefineQuery(before))
        {
            var query = RevisedText(before.Query, focus, mode)!;
            candidate = query == before.Query ? before : before with { Query = query, Page = 1 };
        }
        else
        {
            return before;
        }

        // The draft must itself satisfy the same input and privacy rules as a live request.
        return SearchRequest.Parse(SearchBatchInput.ToWire(candidate));
    }

    private static string? RevisedText(string? original, string? focus, string mode)
    {
        var current = original is null ? null : Spaces.Replace(original.Trim(), " ");
        if (focus is null)
            return current;
        var term = Spaces.Replace(focus, " ");
        if (current is null || mode == SearchBatchInput.ReplaceMode)
            return term;

        if (Turkish.IndexOf(current, term, CompareOptions.IgnoreCase) >= 0)
            return current;
        return current + " " + term;
    }

    private static bool CanRefineQuery(SearchRequest request) => !CourtPortalSearchClient.IsCitation(request.Query) && request.Source switch
    {
        "kanun" => request.LawLocator?.Number is null,
        "aym-norm" or "aym-individual" or "tbmm-teklif" or LegislativeSources.Committee => request.Query.Any(char.IsLetter),
        "bedesten" or "yargitay" or "danistay" or "istinaf" or "yerel" or "yargitay-portal" or "danistay-portal" or
        "uyap-emsal" or "kyb" or "uyusmazlik" or "sayistay-daire" or "sayistay-temyiz" or "sayistay-genel" or "tbmm-tutanak" => true,
        _ => false
    };
}
