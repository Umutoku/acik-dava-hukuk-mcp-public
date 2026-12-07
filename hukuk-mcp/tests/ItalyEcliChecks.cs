using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class ItalyEcliChecks
{
    private const string Id = "ECLI:IT:COST:2024:192";
    private const string AnnualZip = "Cc_Opendata_Pronunce_2024.zip";
    private const string AnnualXml = "Cc_Opendata_Pronunce_2024.xml";
    private const string BodyMarker = "A long body that must never leave the approved file.";

    internal static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var record = Record();
        var xml = Xml(Record(number: 191), record);
        var annual = Zip((AnnualXml, xml, 0));
        var path = FilePath("selected.zip", Zip((AnnualZip, annual, 0), ("Cc_Opendata_Pronunce_2023.zip", [0], 0)));
        var result = ItalyEcliPreview.Preview(Arguments(path));
        if (result is not { Ecli: Id, Year: 2024, Number: 192, DecisionType: "Sentenza", License: "CC BY-SA 3.0",
                SourceDateConflict: false } || result.DecisionDate != new DateOnly(2023, 11, 23) ||
            result.DepositDate != new DateOnly(2024, 12, 3) ||
            result.AnnualXmlSha256 != Convert.ToHexStringLower(SHA256.HashData(xml)) ||
            !result.SourceUrl.EndsWith(Uri.EscapeDataString(Id), StringComparison.Ordinal))
            throw new InvalidOperationException("Italian archival ECLI should preserve the two exact dates and XML fingerprint.");

        var singleYear = FilePath("annual.zip", annual);
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        if (ItalyEcliPreview.Run(Arguments(singleYear), stdout, stderr) != 0 || stderr.GetStringBuilder().Length != 0 ||
            stdout.ToString().Contains(BodyMarker, StringComparison.Ordinal) ||
            stdout.ToString().Contains("annual.zip", StringComparison.Ordinal))
            throw new InvalidOperationException("The approved annual ZIP must return metadata only.");
        using var output = JsonDocument.Parse(stdout.ToString());
        if (output.RootElement.GetProperty("annualXmlSha256").GetString() != result.AnnualXmlSha256)
            throw new InvalidOperationException("Master and annual ZIP should verify the same XML.");

        var conflicting = DecisionFile("chronology.zip", Xml(Record(decisionDate: "21/10/2024", depositDate: "03/02/2024")));
        if (ItalyEcliPreview.Preview(Arguments(conflicting)) is not { SourceDateConflict: true })
            throw new InvalidOperationException("A conflict in the publisher's dates must be visible.");

        Expect("invalid-parameters", Arguments("relative.zip"));
        Expect("invalid-parameters", Arguments(path, "ECLI:IT:COST:2024:0192"));
        Expect("invalid-parameters", Arguments(path, "ECLI:IT:CASS:2024:192"));
        Expect("missing-italy-ecli-year", Arguments(path, "ECLI:IT:COST:1956:1"));
        Expect("missing-italy-ecli-decision", Arguments(path, "ECLI:IT:COST:2024:193"));
        Expect("italy-ecli-identity-unverified", Arguments(DecisionFile("duplicate.zip", Xml(record, record))));
        Expect("italy-ecli-identity-unverified", Arguments(DecisionFile("number-mismatch.zip", Xml(Record(number: 193, ecliNumber: 192)))));
        Expect("italy-ecli-identity-unverified", Arguments(DecisionFile("ecli-mismatch.zip", Xml(Record(ecliNumber: 193)))));
        Expect("invalid-italy-ecli-xml", Arguments(DecisionFile("malformed.zip", Encoding.UTF8.GetBytes("<elenco_pronunce>" + record))));
        Expect("invalid-italy-ecli-xml", Arguments(DecisionFile("extra-header.zip",
            Xml(record.Replace("</pronuncia>", "<pronuncia_testata /></pronuncia>", StringComparison.Ordinal)))));
        Expect("invalid-italy-ecli-xml", Arguments(DecisionFile("oversize-field.zip",
            Xml(record.Replace(Id, new string('X', 1024), StringComparison.Ordinal)))));
        Expect("invalid-italy-ecli-xml", Arguments(DecisionFile("dtd.zip",
            Encoding.UTF8.GetBytes("<!DOCTYPE elenco_pronunce [<!ENTITY data SYSTEM 'file:///unused'>]>" + Encoding.UTF8.GetString(xml)))));
        Expect("invalid-italy-ecli-archive", Arguments(FilePath("duplicates.zip", Zip((AnnualZip, annual, 0), (AnnualZip, annual, 0)))));
        Expect("invalid-italy-ecli-archive", Arguments(FilePath("path.zip", Zip(("../" + AnnualZip, annual, 0)))));
        Expect("invalid-italy-ecli-archive", Arguments(FilePath("link.zip", Zip((AnnualZip, annual, unchecked((int)0xA1FF0000))))));
        Expect("invalid-italy-ecli-archive", Arguments(FilePath("truncated.zip", annual[..^30])));
        Expect("invalid-italy-ecli-archive", Arguments(FilePath("checksum.zip", CorruptChecksum(annual))));
        Console.WriteLine("Italy ECLI preview OK · nested official archive layout, exact identity, separate dates, CRC and metadata only");

        string DecisionFile(string name, byte[] decisionXml) => FilePath(name, Zip((AnnualXml, decisionXml, 0)));

        string FilePath(string name, byte[] bytes)
        {
            var file = Path.Combine(directory, name);
            File.WriteAllBytes(file, bytes);
            return file;
        }
    }

    private static string[] Arguments(string path, string ecli = Id) =>
        [ItalyEcliPreview.Command, "--approve-archive", path, "--ecli", ecli];

    private static byte[] Xml(params string[] records) => Encoding.UTF8.GetBytes("<elenco_pronunce>" +
        string.Concat(records) + "</elenco_pronunce>");

    private static string Record(int number = 192, int? ecliNumber = null, string decisionDate = "23/11/2023",
        string depositDate = "03/12/2024") => $"""
        <pronuncia>
          <pronuncia_testata>
            <anno_pronuncia>2024</anno_pronuncia>
            <numero_pronuncia>{number}</numero_pronuncia>
            <ecli>ECLI:IT:COST:2024:{ecliNumber ?? number}</ecli>
            <tipologia_pronuncia>S</tipologia_pronuncia>
            <data_decisione>{decisionDate}</data_decisione>
            <data_deposito>{depositDate}</data_deposito>
          </pronuncia_testata>
          <pronuncia_testo><testo>{BodyMarker}</testo></pronuncia_testo>
        </pronuncia>
        """;

    private static byte[] Zip(params (string Name, byte[] Data, int Attributes)[] entries)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var item in entries)
            {
                var entry = zip.CreateEntry(item.Name);
                entry.ExternalAttributes = item.Attributes;
                using var stream = entry.Open();
                stream.Write(item.Data);
            }
        }

        return output.ToArray();
    }

    private static byte[] CorruptChecksum(byte[] original)
    {
        var copy = (byte[])original.Clone();
        var directory = BinaryPrimitives.ReadInt32LittleEndian(copy.AsSpan(copy.Length - 6, 4));
        copy[directory + 16] ^= 1;
        return copy;
    }

    private static void Expect(string code, string[] arguments)
    {
        try { ItalyEcliPreview.Preview(arguments); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected Italian archival ECLI preview to return {code}.");
    }
}
