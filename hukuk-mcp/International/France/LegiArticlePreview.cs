using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;

namespace AcikDava.HukukMcp;

internal static class LegiArticlePreview
{
    internal const string Command = "legi-article-preview";
    private const string ApproveXml = "--approve-xml";
    private const string ApproveArchive = "--approve-legi-archive";
    private const string Article = "--article";
    private const string EffectiveOn = "--effective-on";
    private const int MaximumFiles = 8;
    private const string Publisher = "Direction de l’information légale et administrative (DILA)";
    private const string Archive = "https://echanges.dila.gouv.fr/OPENDATA/LEGI/";
    private const string Dataset = "https://www.data.gouv.fr/datasets/legi-codes-lois-et-reglements-consolides";
    private const string LegalPortal = "https://www.legifrance.gouv.fr/";

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            var result = Preview(args, DateOnly.FromDateTime(DateTime.UtcNow));
            output.WriteLine(JsonSerializer.Serialize(result, LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure error)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static LegiArticleResult Preview(string[] args, DateOnly today)
    {
        if (args is not [Command, .. var fileArgs, Article, var articleId, EffectiveOn, var effectiveOn] ||
            fileArgs.Length is < 2 or > MaximumFiles * 2 || fileArgs.Length % 2 != 0 ||
            !LegiArticleXml.IsArticleId(articleId) || !LegiArticleXml.TryDate(effectiveOn, out var date) || date > today)
            throw Arguments();

        if (fileArgs is [ApproveArchive, var archivePath])
            return FromArchive(archivePath, articleId, date);

        var files = ApprovedPaths(fileArgs);
        var editions = new Dictionary<string, LegiArticleXml>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var xml = ReadApprovedXml(file);
            if (!editions.TryAdd(xml.Edition.ArticleId, xml))
                throw Conflict();
        }
        var anchor = editions.GetValueOrDefault(articleId) ?? throw MissingAnchor();
        var expected = ExpectedEdition(anchor, date);
        var selected = editions.GetValueOrDefault(expected.ArticleId) ?? throw MissingEdition(expected);
        return Result(anchor, expected, selected, date, null);
    }

    private static LegiArticleResult FromArchive(string path, string articleId, DateOnly date)
    {
        try
        {
            using var archive = new DilaTarArchive(path, DilaArchiveKind.Legi);
            var anchorBytes = archive.ReadXml(articleId, LegiArticleXml.MaximumBytes) ?? throw MissingAnchor();
            var anchor = LegiArticleXml.Parse(anchorBytes);
            if (anchor.Edition.ArticleId != articleId)
                throw Conflict();

            var expected = ExpectedEdition(anchor, date);
            var selected = expected.ArticleId == articleId
                ? anchor
                : LegiArticleXml.Parse(archive.ReadXml(expected.ArticleId, LegiArticleXml.MaximumBytes) ?? throw MissingEdition(expected));
            var origin = new DilaArchiveOrigin(archive.FileName, archive.ReleaseTimestamp, Archive + archive.FileName);
            return Result(anchor, expected, selected, date, origin);
        }
        catch (XmlException)
        {
            throw new ResearchFailure("invalid-legi-xml", ResearchMessages.Get(ResearchMessages.LegiInvalidXml));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    private static LegiArticleEdition ExpectedEdition(LegiArticleXml anchor, DateOnly date)
    {
        var matches = anchor.Versions.Where(version => version.Contains(date)).Take(2).ToArray();
        if (matches.Length > 1)
            throw Conflict();
        if (matches is not [var expected])
            throw new ResearchFailure("legi-date-outside-archive", ResearchMessages.Get(ResearchMessages.LegiDateOutsideArchive));
        return expected;
    }

    private static LegiArticleResult Result(LegiArticleXml anchor, LegiArticleEdition expected, LegiArticleXml selected,
        DateOnly date, DilaArchiveOrigin? origin)
    {
        if (selected.Edition != expected || selected.LegalTextId != anchor.LegalTextId || selected.IsCode != anchor.IsCode ||
            !selected.Versions.Contains(anchor.Edition))
            throw Conflict();

        var section = selected.IsCode ? "codes" : "loda";
        var url = $"{LegalPortal}{section}/article_lc/{expected.ArticleId}/{date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        var end = expected.EndExclusive == LegiArticleXml.OpenEndMarker ? (DateOnly?)null : expected.EndExclusive;
        var evidence = origin is null ? "approved-local-dila-legi-xml" : "approved-local-dila-legi-tar-gz";
        return new(evidence, Publisher, Archive, Dataset, "Licence Ouverte / Open Licence",
            anchor.Edition.ArticleId, expected.ArticleId, selected.LegalTextId, expected.Number, expected.ArchiveState, date,
            expected.Start, end, selected.Sha256, anchor.Sha256, url, selected.Text, origin);
    }

    private static string[] ApprovedPaths(string[] fileArgs)
    {
        var approved = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        for (var i = 0; i < fileArgs.Length; i += 2)
        {
            var path = fileArgs[i + 1];
            if (fileArgs[i] != ApproveXml || !DilaTarArchive.IsApprovedPath(path, ".xml") || !approved.Add(Path.GetFullPath(path)))
                throw Arguments();
        }
        return approved.ToArray();
    }

    private static LegiArticleXml ReadApprovedXml(string path)
    {
        try
        {
            var bytes = LocalEvidenceFile.ReadFile(path, LegiArticleXml.MaximumBytes, CancellationToken.None);
            return LegiArticleXml.Parse(bytes);
        }
        catch (XmlException)
        {
            throw new ResearchFailure("invalid-legi-xml", ResearchMessages.Get(ResearchMessages.LegiInvalidXml));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    internal static ResearchFailure Arguments() => new("invalid-parameters", ResearchMessages.Get(ResearchMessages.LegiArguments));

    private static ResearchFailure Conflict() => new("conflicting-legi-edition", ResearchMessages.Get(ResearchMessages.LegiConflict));

    private static ResearchFailure MissingAnchor() =>
        new("missing-legi-anchor", ResearchMessages.Get(ResearchMessages.LegiMissingAnchor));

    private static ResearchFailure MissingEdition(LegiArticleEdition edition) =>
        new("missing-legi-edition", string.Format(CultureInfo.InvariantCulture,
            ResearchMessages.Get(ResearchMessages.LegiMissingEdition), edition.ArticleId));
}

internal sealed record LegiArticleResult(
    string Evidence, string Publisher, string ArchiveUrl, string DatasetUrl, string Licence,
    string AnchorArticleId, string ArticleId, string LegalTextId, string ArticleNumber, string ArchiveState,
    DateOnly EffectiveOn, DateOnly EffectiveFrom, DateOnly? EffectiveUntilExclusive,
    string XmlSha256, string AnchorXmlSha256, string SourceUrl, string Text,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DilaArchiveOrigin? Archive);

