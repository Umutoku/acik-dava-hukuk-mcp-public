using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using AcikDava.HukukMcp;

internal static class DilaCassDecisionChecks
{
    private const string Id = "JURITEXT000055128152";
    private const string Fixture = """
        <TEXTE_JURI_JUDI><META>
          <META_COMMUN><ID>JURITEXT000055128152</ID><ORIGINE>JURI</ORIGINE><NATURE>ARRET</NATURE></META_COMMUN>
          <META_SPEC>
            <META_JURI><DATE_DEC>2026-11-19</DATE_DEC><JURIDICTION>Cour de cassation</JURIDICTION></META_JURI>
            <META_JURI_JUDI><NUMEROS_AFFAIRES><NUMERO_AFFAIRE>23-21437</NUMERO_AFFAIRE><NUMERO_AFFAIRE>24-11.730</NUMERO_AFFAIRE></NUMEROS_AFFAIRES>
            <FORMATION>CHAMBRE_CIVILE_2</FORMATION><DEMANDEUR>Personne exemple</DEMANDEUR></META_JURI_JUDI>
          </META_SPEC>
        </META><TEXTE>Bloc confidentiel synthétique</TEXTE></TEXTE_JURI_JUDI>
        """;

    internal static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Id + ".xml");
        string[] args = [DilaCassDecisionPreview.Command, "--approve-xml", path, "--id", Id];
        File.WriteAllText(path, Fixture);
        var result = DilaCassDecisionPreview.Preview(args);
        if (result.Id != Id || result.DecisionDate != new DateOnly(2026, 11, 19) || result.Formation != "CHAMBRE_CIVILE_2" ||
            !result.DocketNumbers.SequenceEqual(["23-21437", "24-11.730"]) ||
            result.Sha256 != Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) ||
            result.SourceUrl != "https://www.legifrance.gouv.fr/juri/id/" + Id)
            throw new InvalidOperationException("DILA CASS exact local evidence mismatch.");
        using var output = new StringWriter();
        using var errors = new StringWriter();
        if (DilaCassDecisionPreview.Run(args, output, errors) != 0 || output.ToString().Contains("exemple", StringComparison.Ordinal) ||
            output.ToString().Contains("confidentiel", StringComparison.Ordinal) || errors.GetStringBuilder().Length != 0 ||
            Directory.EnumerateFileSystemEntries(directory).Count() != 1)
            throw new InvalidOperationException("DILA CASS preview exposed body or created extra output.");

        Expect("dila-cass-identity-unverified", () => DilaCassDecisionPreview.Preview([.. args[..4], "JURITEXT000055128161"]));
        Expect("invalid-parameters", () => DilaCassDecisionPreview.Preview([args[0], args[1], "relative.xml", args[3], Id]));
        foreach (var malformed in new[]
        {
            Fixture.Replace("2026-11-19", "2026-02-31", StringComparison.Ordinal),
            Fixture.Replace("Cour de cassation", "Conseil d'État", StringComparison.Ordinal),
            Fixture.Replace("24-11.730", "23-21437", StringComparison.Ordinal),
            Fixture.Replace("<META_COMMUN>", "<META_COMMUN/><META_COMMUN>", StringComparison.Ordinal),
            "<!DOCTYPE TEXTE_JURI_JUDI [<!ENTITY probe SYSTEM 'file:///never-open'>]>" + Fixture
        })
        {
            File.WriteAllText(path, malformed);
            Expect("invalid-dila-cass-xml", () => DilaCassDecisionPreview.Preview(args));
        }

        VerifyArchive(directory);

        Console.WriteLine("DILA CASS preview OK · exact local Cour de cassation XML · metadata and SHA-256 only · wrong identity, duplicate and DTD rejected");
    }

    private static void VerifyArchive(string directory)
    {
        var archive = Path.Combine(directory, "CASS_20261124-221545.tar.gz");
        string[] input = [DilaCassDecisionPreview.Command, "--approve-cass-archive", archive, "--id", Id];
        var directoryMember = "cass/juri/" + Id + ".xml";
        WriteArchive(archive, "cass/autre.xml", directoryMember);
        var result = DilaCassDecisionPreview.Preview(input);
        if (result is not { Id: Id, Proof: "approved-local-dila-cass-tar-gz", Archive.FileName: "CASS_20261124-221545.tar.gz" } ||
            result.Sha256 != Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Fixture))) ||
            Directory.EnumerateFileSystemEntries(directory).Count() != 2)
            throw new InvalidOperationException("CASS archive must select one explicit XML and leave the archive unextracted.");

        var compressed = File.ReadAllBytes(archive);
        File.WriteAllBytes(archive, compressed[..^8]);
        Expect("invalid-cass-archive", () => DilaCassDecisionPreview.Preview(input));
        WriteArchive(archive, "cass/autre.xml");
        Expect("missing-cass-decision", () => DilaCassDecisionPreview.Preview(input));
        WriteArchive(archive, directoryMember, "duplicate/" + Id + ".xml");
        Expect("invalid-cass-archive", () => DilaCassDecisionPreview.Preview(input));
        WriteArchive(archive, "../" + Id + ".xml");
        Expect("invalid-cass-archive", () => DilaCassDecisionPreview.Preview(input));
    }

    private static void WriteArchive(string path, params string[] entries)
    {
        using var output = File.Create(path);
        using var gzip = new GZipStream(output, CompressionMode.Compress);
        using var writer = new TarWriter(gzip);
        foreach (var name in entries)
        {
            using var data = new MemoryStream(Encoding.UTF8.GetBytes(Fixture));
            writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = data });
        }
    }

    private static void Expect(string code, Action check)
    {
        try { check(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException("Expected failure " + code);
    }
}
