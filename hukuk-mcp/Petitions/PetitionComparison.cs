using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed record PetitionPair(string LeftId, string RightId)
{
    internal const string Tool = "petition_compare";

    internal bool Valid() => Id(LeftId) && Id(RightId) && LeftId != RightId;

    internal static bool Id(string? value) =>
        value is { Length: 32 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}

internal sealed class PetitionComparison(string manifest)
{
    internal const int ExcerptLimit = 20;
    private const int MaximumLines = 600;
    private const int MaximumCharacters = 100_000;
    private const int MaximumFieldEntries = 10;
    private const int MaximumLineExcerpt = 400;
    private const int MaximumFieldExcerpt = 160;
    private static readonly Regex[] FieldPatterns =
    [
        new(@"^\s*(?:mahkeme|davacı|davalı|vekil[iı]?|konu|talep|deliller|sonuç ve istem)\s*:\s*\S.*$", RegexOptions.IgnoreCase),
        new(@"(?<!\w)(?:\d{4}-\d{2}-\d{2}|\d{1,2}[./]\d{1,2}[./]\d{2,4})(?!\w)"),
        new(@"(?<!\w)(?:₺\s*\d[\d.,]*|\d[\d.,]*\s*(?:TL|₺|EUR|USD))(?!\w)", RegexOptions.IgnoreCase),
        new(@"(?<!\w)(?:E\.|K\.|Esas|Karar)\s*:?\s*\d{4}/\d+", RegexOptions.IgnoreCase),
        new(@"(?<!\w)(?:\d{1,5}\s+sayılı\s+(?:[\p{L}]+\s+){0,5}Kanun(?:un)?|(?:m\.|madde)\s*\d+(?:/\d+)?)", RegexOptions.IgnoreCase)
    ];
    private static readonly string[] FieldLabels =
    [
        ResearchMessages.PetitionFieldHeaders, ResearchMessages.PetitionFieldDates, ResearchMessages.PetitionFieldAmounts,
        ResearchMessages.PetitionFieldDecisions, ResearchMessages.PetitionFieldStatutes
    ];
    private readonly string directory = Path.GetDirectoryName(manifest)!;

    internal PetitionReview Compare(PetitionPair input, CancellationToken cancellation)
    {
        if (!input.Valid())
            throw Error("invalid-parameters", ResearchMessages.PetitionInput);
        var (grants, manifestHash) = LocalIndexManifest.Open(manifest, LocalCorpus.Private, cancellation);
        var selected = new[] { input.LeftId, input.RightId }.Select(id =>
            grants.SingleOrDefault(grant => grant.Id == id) ??
            throw Error("needs-review", ResearchMessages.PetitionGrant)).ToArray();
        var left = Read(selected[0], cancellation);
        var right = Read(selected[1], cancellation);
        var comparison = CompareDocuments(left, right, cancellation);
        if (LocalIndexManifest.Open(manifest, LocalCorpus.Private, cancellation).Hash != manifestHash)
            throw LocalEvidenceFile.Unavailable();
        return new(comparison, right.Lines, selected);
    }

    internal static PetitionComparisonResult CompareDocuments(PetitionDocument left, PetitionDocument right, CancellationToken cancellation)
    {
        var (summary, rows) = Diff(left.Lines, right.Lines, cancellation);
        return new(left.Source, right.Source, summary, Fields(left.Lines, right.Lines), rows,
            true, true, ResearchMessages.Get(ResearchMessages.PetitionNotice));
    }

    internal void Revalidate(IReadOnlyList<LocalIndexGrant> selectedGrants, LocalCorpus corpus, CancellationToken cancellation)
    {
        var (grants, manifestHash) = LocalIndexManifest.Open(manifest, corpus, cancellation);
        foreach (var selected in selectedGrants)
        {
            if (!grants.Contains(selected))
                throw Error("needs-review", ResearchMessages.PetitionGrant);
            _ = ApprovedBytes(selected, cancellation);
        }
        if (LocalIndexManifest.Open(manifest, corpus, cancellation).Hash != manifestHash)
            throw LocalEvidenceFile.Unavailable();
    }

    internal PetitionDocument Read(LocalIndexGrant grant, CancellationToken cancellation) =>
        ReadBytes(grant, ApprovedBytes(grant, cancellation), cancellation);

    internal static PetitionDocument ReadBytes(LocalIndexGrant grant, byte[] bytes, CancellationToken cancellation, string? caseId = null)
    {
        var lines = new List<PetitionLine>();
        var partial = false;
        var length = 0;
        var number = 0;
        try
        {
            var (text, partialPdf) = LocalDocumentText.Read(grant.Path, bytes, cancellation,
                observePage: (page, pageText) => AddLines(page, pageText));
            if (Path.GetExtension(grant.Path).ToLowerInvariant() != LocalDocumentText.PdfExtension)
                AddLines(null, text);
            partial |= partialPdf;
            var hash = grant.Sha256.ToLowerInvariant();
            return !lines.Any(line => !string.IsNullOrWhiteSpace(line.Text))
                ? throw new InvalidDataException()
                : new(new(grant.Id, grant.Title, caseId, partial ? "partial" : "ready", hash,
                    Hash(Encoding.UTF8.GetBytes(text)), hash, grant.SourceLabel, grant.SourceUrl), lines.ToArray());
        }
        catch (Exception failure) when (failure is not (OperationCanceledException or OutOfMemoryException))
        {
            throw Error("document-unreadable", ResearchMessages.PetitionUnreadable);
        }

        void AddLines(int? page, string text)
        {
            foreach (var original in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = new string(original.Select(character => char.IsControl(character) ? ' ' : character).ToArray());
                number++;
                if (partial || lines.Count == MaximumLines || line.Length > MaximumCharacters - length)
                {
                    partial = true;
                    return;
                }
                length += line.Length;
                lines.Add(new(number, page, line));
            }
        }
    }

    private byte[] ApprovedBytes(LocalIndexGrant grant, CancellationToken cancellation)
    {
        try
        {
            return LocalIndexManifest.OpenDocument(directory, grant, cancellation);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw Error("needs-review", ResearchMessages.PetitionGrant);
        }
    }

    private static (PetitionSummary Summary, PetitionRow[] Rows) Diff(PetitionLine[] left, PetitionLine[] right, CancellationToken cancellation)
    {
        var matches = new ushort[left.Length + 1, right.Length + 1];
        for (var a = left.Length - 1; a >= 0; a--)
        {
            cancellation.ThrowIfCancellationRequested();
            for (var b = right.Length - 1; b >= 0; b--)
                matches[a, b] = left[a].Text == right[b].Text
                    ? (ushort)(1 + matches[a + 1, b + 1])
                    : Math.Max(matches[a + 1, b], matches[a, b + 1]);
        }
        var removed = new List<PetitionLine>();
        var added = new List<PetitionLine>();
        var rows = new List<PetitionRow>();
        var unchanged = 0;
        int removedCount = 0, addedCount = 0, modified = 0;
        var allRemoved = new List<string>();
        var allAdded = new List<string>();
        int i = 0, j = 0;
        while (i < left.Length || j < right.Length)
        {
            if (i < left.Length && j < right.Length && left[i].Text == right[j].Text)
            {
                Flush();
                unchanged++;
                i++;
                j++;
            }
            else if (j == right.Length || i < left.Length && matches[i + 1, j] >= matches[i, j + 1])
                removed.Add(left[i++]);
            else
                added.Add(right[j++]);
        }
        Flush();
        var moved = allRemoved.GroupBy(text => text, StringComparer.Ordinal).Where(group => group.Count() == 1)
            .Select(group => group.Key).Intersect(allAdded.GroupBy(text => text, StringComparer.Ordinal)
                .Where(group => group.Count() == 1).Select(group => group.Key), StringComparer.Ordinal).Count();
        return (new(unchanged, addedCount, removedCount, modified, moved), rows.ToArray());

        void Flush()
        {
            for (var index = 0; index < Math.Max(removed.Count, added.Count); index++)
            {
                var before = index < removed.Count ? removed[index] : null;
                var after = index < added.Count ? added[index] : null;
                if (before is not null && after is not null)
                    modified++;
                else if (before is null)
                    addedCount++;
                else
                    removedCount++;
                if (rows.Count < ExcerptLimit)
                    rows.Add(new(Fit(before?.Text, MaximumLineExcerpt), Fit(after?.Text, MaximumLineExcerpt),
                        before?.Number, after?.Number, before?.Page, after?.Page));
            }
            allRemoved.AddRange(removed.Select(line => line.Text));
            allAdded.AddRange(added.Select(line => line.Text));
            removed.Clear();
            added.Clear();
        }
    }

    private static PetitionField[] Fields(PetitionLine[] left, PetitionLine[] right)
    {
        var fields = new List<PetitionField>();
        for (var i = 0; i < FieldPatterns.Length; i++)
        {
            var a = Extract(left, FieldPatterns[i]);
            var b = Extract(right, FieldPatterns[i]);
            var removed = a.Where(value => !b.ContainsKey(value.Key)).Take(MaximumFieldEntries).Select(pair => pair.Value).ToArray();
            var added = b.Where(value => !a.ContainsKey(value.Key)).Take(MaximumFieldEntries).Select(pair => pair.Value).ToArray();
            if (removed.Length + added.Length > 0)
                fields.Add(new(ResearchMessages.Get(FieldLabels[i]), removed, added));
        }
        return fields.ToArray();

        static Dictionary<string, PetitionFieldValue> Extract(PetitionLine[] lines, Regex pattern)
        {
            var values = new Dictionary<string, PetitionFieldValue>(StringComparer.Ordinal);
            foreach (var line in lines)
                foreach (Match match in pattern.Matches(line.Text))
                    values.TryAdd(match.Value, new(Fit(match.Value, MaximumFieldExcerpt), line.Number, line.Page));
            return values;
        }
    }

    internal static string Fit(string? text, int max)
    {
        if (text is null || text.Length <= max)
            return text ?? "";
        return text[..(char.IsLowSurrogate(text[max - 1]) ? max - 2 : max - 1)] + "…";
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    internal static ResearchFailure Error(string code, string resource) => new(code, ResearchMessages.Get(resource));
}

internal sealed record PetitionSource(string Id, string Name, string? CaseId, string Status, string Hash, string TextHash,
    string Revision, string SourceLabel, string? SourceUrl);
internal sealed record PetitionDocument(PetitionSource Source, PetitionLine[] Lines);
internal sealed record PetitionLine(int Number, int? Page, string Text);
internal sealed record PetitionSummary(int Unchanged, int Added, int Removed, int Modified, int Moved);
internal sealed record PetitionFieldValue(string Value, int Number, int? Page);
internal sealed record PetitionField(string Kind, PetitionFieldValue[] Removed, PetitionFieldValue[] Added);
internal sealed record PetitionRow(string Left, string Right, int? LeftNumber, int? RightNumber, int? LeftPage, int? RightPage);
internal sealed record PetitionComparisonResult(PetitionSource Left, PetitionSource Right, PetitionSummary Summary,
    PetitionField[] Fields, PetitionRow[] Rows, bool Excerpt, bool UntrustedContent, string Notice);
internal sealed record PetitionReview(PetitionComparisonResult Comparison, PetitionLine[] RightLines, LocalIndexGrant[] Grants);
