using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class LegiArticleChecks
{
    private const string Older = "LEGIARTI000000000001";
    private const string Newer = "LEGIARTI000000000002";
    private const string TextId = "LEGITEXT000000000003";
    private const string Start = "2010-01-01";
    private const string Change = "2020-01-01";
    private const string OpenEnd = "2999-01-01";
    private static readonly DateOnly Today = new(2026, 11, 30);

    internal static void Run()
    {
        var root = Directory.CreateTempSubdirectory("hukuk-mcp-dila-");
        try
        {
            var older = Path.Combine(root.FullName, Older + ".xml");
            var newer = Path.Combine(root.FullName, Newer + ".xml");
            var olderSource = Fixture(Older, Start, Change, "MODIFIE", "<p>Première <em>version</em>.</p><p>Suite.</p>");
            var newerSource = Fixture(Newer, Change, OpenEnd, "VIGUEUR", "<p>Nouvelle version.</p>");
            File.WriteAllText(older, olderSource);
            File.WriteAllText(newer, newerSource);

            var original = Preview(Older, "2019-12-31", older);
            if (original.ArticleId != Older || original.Text != "Première version.\nSuite." ||
                original.EffectiveUntilExclusive != new DateOnly(2020, 1, 1) || original.XmlSha256 != original.AnchorXmlSha256 ||
                !original.SourceUrl.EndsWith($"/codes/article_lc/{Older}/2019-12-31", StringComparison.Ordinal))
                throw new InvalidOperationException("The approved original LEGI edition lost its period, identity or text.");

            var updated = Preview(Older, Change, older, newer);
            if (updated.ArticleId != Newer || updated.EffectiveUntilExclusive is not null ||
                updated.Text != "Nouvelle version." || updated.XmlSha256 == updated.AnchorXmlSha256)
                throw new InvalidOperationException("A LEGI boundary must choose the explicitly approved successor.");

            // The successor sits next to the source; without explicit approval it must stay unopened.
            Expect("missing-legi-edition", () => Preview(Older, Change, older));
            Expect("missing-legi-anchor", () => Preview(Older, Change, newer));
            Expect("legi-date-outside-archive", () => Preview(Older, "2009-12-31", older, newer));
            Expect("invalid-parameters", () => Preview(Older, "2027-01-01", older, newer));
            Expect("invalid-parameters", () => Preview(Older, Change, older, older));
            Expect("invalid-parameters", () => Preview(Older, Change, "unapproved.xml"));
            Expect("local-approval-unavailable", () => Preview(Older, Change, Path.Combine(root.FullName, "missing.xml")));

            File.WriteAllText(newer, newerSource.Replace(TextId, "LEGITEXT000000000005", StringComparison.Ordinal));
            Expect("conflicting-legi-edition", () => Preview(Older, Change, older, newer));
            File.WriteAllText(newer, newerSource);
            File.WriteAllText(older, olderSource.Replace(Link(Newer, Change, OpenEnd, "VIGUEUR"),
                Link(Newer, "2019-12-30", OpenEnd, "VIGUEUR"), StringComparison.Ordinal));
            Expect("conflicting-legi-edition", () => Preview(Older, "2019-12-31", older, newer));

            File.WriteAllText(older, "<!DOCTYPE ARTICLE SYSTEM 'https://example.invalid/external.dtd'>" + olderSource);
            Expect("invalid-legi-xml", () => Preview(Older, "2019-12-31", older));
            File.WriteAllText(older, olderSource);
            using var output = new StringWriter();
            using var errors = new StringWriter();
            if (LegiArticlePreview.Run(Arguments(Older, "2019-12-31", older), output, errors) != 0 || errors.ToString().Length != 0)
                throw new InvalidOperationException("The LEGI preview command must write a successful local result.");
            using var result = JsonDocument.Parse(output.ToString());
            if (result.RootElement.GetProperty("articleId").GetString() != Older || Directory.GetFiles(root.FullName).Length != 2)
                throw new InvalidOperationException("The LEGI preview must return the selected ID without creating files.");

            CheckArchive(root.FullName, olderSource, newerSource);
        }
        finally
        {
            root.Delete(recursive: true);
        }

        Console.WriteLine("DILA LEGI OK · approved XML and streamed archive · exclusive date boundary · missing, link and duplicate entries rejected");
    }

    private static void CheckArchive(string root, string olderSource, string newerSource)
    {
        const string fileName = "LEGI_20261108-210452.tar.gz";
        var file = Path.Combine(root, fileName);
        var first = Article($"legi/first/{Older}.xml", olderSource);
        var next = Article($"legi/next/{Newer}.xml", newerSource);
        // The successor can appear before the anchor in the supplied archive.
        WriteArchive(file, next, first);
        var result = PreviewArchive(file, Change);
        if (result.Evidence != "approved-local-dila-legi-tar-gz" || result.ArticleId != Newer ||
            result.Text != "Nouvelle version." || result.Archive is not { FileName: fileName } origin ||
            !origin.DownloadUrl.EndsWith("/LEGI/" + fileName, StringComparison.Ordinal) ||
            Directory.GetFiles(root).Length != 3)
            throw new InvalidOperationException("The LEGI archive must verify the exact edition without extracting files.");

        var compressed = File.ReadAllBytes(file);
        File.WriteAllBytes(file, compressed[..^8]);
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        File.WriteAllBytes(file, compressed[..^1]);
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        compressed[^1] ^= 0xff; // gzip uncompressed size
        File.WriteAllBytes(file, compressed);
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        compressed[^1] ^= 0xff;
        compressed[^8] ^= 0xff; // gzip CRC
        File.WriteAllBytes(file, compressed);
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));

        WriteArchive(file, Article($"legi/first/{Older}.xml", olderSource));
        Expect("missing-legi-edition", () => PreviewArchive(file, Change));
        WriteArchive(file, Article($"legi/first/{Older}.xml", olderSource), Article($"legi/other/{Older}.xml", olderSource));
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        WriteArchive(file, Article($"../{Older}.xml", olderSource));
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        WriteArchive(file, new GnuTarEntry(TarEntryType.SymbolicLink, $"legi/{Older}.xml") { LinkName = "private.xml" });
        Expect("invalid-legi-archive", () => PreviewArchive(file, Change));
        WriteArchive(file, Article($"legi/{Older}.xml", newerSource));
        Expect("conflicting-legi-edition", () => PreviewArchive(file, Change));
        Expect("invalid-parameters", () => PreviewArchive(Path.Combine(root, "renamed.tar.gz"), Change));

        static LegiArticleResult PreviewArchive(string path, string date) => LegiArticlePreview.Preview(
            [LegiArticlePreview.Command, "--approve-legi-archive", path, "--article", Older, "--effective-on", date], Today);
    }

    private static GnuTarEntry Article(string name, string xml) => new(TarEntryType.RegularFile, name)
    {
        DataStream = new MemoryStream(Encoding.UTF8.GetBytes(xml), writable: false)
    };

    private static void WriteArchive(string path, params GnuTarEntry[] entries)
    {
        using var file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        using var tar = new TarWriter(gzip, TarEntryFormat.Gnu);
        foreach (var entry in entries)
        {
            using var data = entry.DataStream;
            tar.WriteEntry(entry);
        }
    }

    private static LegiArticleResult Preview(string id, string date, params string[] paths) =>
        LegiArticlePreview.Preview(Arguments(id, date, paths), Today);

    private static string[] Arguments(string id, string date, params string[] paths) =>
        [LegiArticlePreview.Command, .. paths.SelectMany(path => new[] { "--approve-xml", path }), "--article", id, "--effective-on", date];

    private static string Fixture(string id, string start, string end, string state, string text) => $"""
        <ARTICLE>
          <META><META_COMMUN><ID>{id}</ID><ORIGINE>LEGI</ORIGINE><NATURE>Article</NATURE></META_COMMUN>
          <META_SPEC><META_ARTICLE><NUM>1</NUM><ETAT>{state}</ETAT><DATE_DEBUT>{start}</DATE_DEBUT><DATE_FIN>{end}</DATE_FIN></META_ARTICLE></META_SPEC></META>
          <CONTEXTE><TEXTE cid="{TextId}" nature="CODE"/></CONTEXTE>
          <VERSIONS>{Link(Older, Start, Change, "MODIFIE")}{Link(Newer, Change, OpenEnd, "VIGUEUR")}</VERSIONS>
          <BLOC_TEXTUEL><CONTENU>{text}</CONTENU></BLOC_TEXTUEL>
        </ARTICLE>
        """;

    private static string Link(string id, string start, string end, string state) =>
        $"""<VERSION etat="{state}"><LIEN_ART id="{id}" num="1" etat="{state}" origine="LEGI" debut="{start}" fin="{end}"/></VERSION>""";

    private static void Expect(string code, Action execute)
    {
        try { execute(); }
        catch (ResearchFailure failure) when (failure.Code == code) { return; }
        throw new InvalidOperationException($"Expected LEGI failure {code}.");
    }
}
