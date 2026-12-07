using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;

namespace AcikDava.HukukMcp;

internal static partial class ItalyEcliPreview
{
    internal const string Command = "italy-ecli-preview";
    private const string ApproveArchive = "--approve-archive";
    private const string Ecli = "--ecli";
    private const string Evidence = "approved-local-italy-court-annual-xml";
    private const string Court = "Corte costituzionale";
    private const string PublisherDataset = "https://dati.cortecostituzionale.it/Scarica_i_dati/Scarica_i_dati";
    private const string PublisherDecision = "https://www.cortecostituzionale.it/actionSchedaPronuncia.do?param_ecli=";
    private const string DatasetLicense = "CC BY-SA 3.0";
    private const string DateFormat = "dd/MM/yyyy";
    private const string AnnualRoot = "elenco_pronunce";
    private const string Pronouncement = "pronuncia";
    private const string Header = "pronuncia_testata";
    private const string Body = "pronuncia_testo";
    private const string DecisionYear = "anno_pronuncia";
    private const string DecisionNumber = "numero_pronuncia";
    private const string DecisionEcli = "ecli";
    private const string DecisionType = "tipologia_pronuncia";
    private const string DecisionDate = "data_decisione";
    private const string DepositDate = "data_deposito";
    private const int FirstDatasetYear = 1956;
    private const int MaxScalarLength = 64;

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            output.WriteLine(JsonSerializer.Serialize(Preview(args), LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure error)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { error.Code, error.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static ItalyEcliPreviewResult Preview(string[] args)
    {
        if (args is not [Command, ApproveArchive, var path, Ecli, var ecli] ||
            !LocalEvidenceFile.IsLocalPath(path) || (OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':')) ||
            !Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            throw Arguments();

        var match = EcliPattern().Match(ecli);
        if (!match.Success || !int.TryParse(match.Groups[1].ValueSpan, NumberStyles.None,
                CultureInfo.InvariantCulture, out var year) || year < FirstDatasetYear)
            throw Arguments();

        try
        {
            var number = int.Parse(match.Groups[2].ValueSpan, CultureInfo.InvariantCulture);
            var xml = ItalyEcliArchive.ReadAnnualXml(Path.GetFullPath(path), year);
            return FindDecision(xml, ecli, year, number);
        }
        catch (XmlException)
        {
            throw Invalid();
        }
        catch (Exception error) when (error is InvalidDataException or EndOfStreamException)
        {
            throw ItalyEcliArchive.Invalid();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    private static ItalyEcliPreviewResult FindDecision(byte[] xml, string ecli, int year, int number)
    {
        using var input = new MemoryStream(xml, writable: false);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = xml.Length
        });
        if (reader.MoveToContent() != XmlNodeType.Element || !IsElement(reader, AnnualRoot) || reader.IsEmptyElement)
            throw Invalid();
        reader.Read();

        Dictionary<string, string>? selected = null;
        var expectedYear = year.ToString(CultureInfo.InvariantCulture);
        var expectedNumber = number.ToString(CultureInfo.InvariantCulture);
        while (reader.MoveToContent() == XmlNodeType.Element)
        {
            if (reader.Depth != 1 || !IsElement(reader, Pronouncement))
                throw Invalid();

            var header = ReadHeader(reader);
            var declaredEcli = RequiredScalar(header, DecisionEcli);
            var matchesNumber = RequiredScalar(header, DecisionYear) == expectedYear &&
                RequiredScalar(header, DecisionNumber) == expectedNumber;
            if (matchesNumber || declaredEcli == ecli)
            {
                if (!matchesNumber || declaredEcli != ecli || selected is not null)
                    throw new ResearchFailure("italy-ecli-identity-unverified", ResearchMessages.Get(ResearchMessages.ItalyEcliIdentity));
                selected = header;
            }

            reader.Read();
        }

        if (reader.NodeType != XmlNodeType.EndElement || !IsElement(reader, AnnualRoot) || reader.Depth != 0)
            throw Invalid();
        reader.Read();
        if (reader.MoveToContent() != XmlNodeType.None)
            throw Invalid();
        if (selected is null)
            throw new ResearchFailure("missing-italy-ecli-decision", ResearchMessages.Get(ResearchMessages.ItalyEcliMissingDecision));

        var kind = RequiredScalar(selected, DecisionType) switch
        {
            "S" => "Sentenza",
            "O" => "Ordinanza",
            _ => throw Invalid()
        };
        var decision = ReadDate(selected, DecisionDate);
        var deposit = ReadDate(selected, DepositDate);
        return new(Evidence, ecli, Court, year, number, kind, decision, deposit,
            deposit < decision || deposit.Year != year, PublisherDecision + Uri.EscapeDataString(ecli), PublisherDataset,
            DatasetLicense, Convert.ToHexStringLower(SHA256.HashData(xml)));
    }

    private static Dictionary<string, string> ReadHeader(XmlReader reader)
    {
        if (reader.IsEmptyElement)
            throw Invalid();

        using var pronouncement = reader.ReadSubtree();
        pronouncement.MoveToContent();
        pronouncement.Read();
        if (pronouncement.MoveToContent() != XmlNodeType.Element || pronouncement.Depth != 1 ||
            !IsElement(pronouncement, Header) || pronouncement.IsEmptyElement)
            throw Invalid();

        var header = new Dictionary<string, string>(capacity: 6, StringComparer.Ordinal);
        var buffer = new char[MaxScalarLength + 1];
        pronouncement.Read();
        while (pronouncement.MoveToContent() == XmlNodeType.Element)
        {
            if (pronouncement.Depth != 2 || pronouncement.NamespaceURI.Length != 0)
                throw Invalid();
            var field = pronouncement.LocalName;
            if (field is DecisionYear or DecisionNumber or DecisionEcli or DecisionType or DecisionDate or DepositDate)
            {
                if (!header.TryAdd(field, ReadScalar(pronouncement, buffer)))
                    throw Invalid();
            }
            else
                pronouncement.Skip();
        }

        if (pronouncement.NodeType != XmlNodeType.EndElement || pronouncement.Depth != 1 || !IsElement(pronouncement, Header))
            throw Invalid();
        pronouncement.Read();
        if (pronouncement.MoveToContent() != XmlNodeType.Element || pronouncement.Depth != 1 || !IsElement(pronouncement, Body))
            throw Invalid();
        pronouncement.Skip();
        if (pronouncement.MoveToContent() != XmlNodeType.EndElement || pronouncement.Depth != 0 || !IsElement(pronouncement, Pronouncement))
            throw Invalid();
        return header;
    }

    private static bool IsElement(XmlReader reader, string name) => reader.LocalName == name && reader.NamespaceURI.Length == 0;

    private static string ReadScalar(XmlReader reader, char[] buffer)
    {
        if (reader.IsEmptyElement || !reader.Read() || reader.NodeType is not (XmlNodeType.Text or XmlNodeType.CDATA))
            throw Invalid();

        var count = 0;
        while (count < buffer.Length)
        {
            var read = reader.ReadValueChunk(buffer, count, buffer.Length - count);
            if (read == 0)
                break;
            count += read;
        }

        if (count is 0 or > MaxScalarLength || !reader.Read() || reader.NodeType != XmlNodeType.EndElement)
            throw Invalid();
        reader.Read();
        var value = buffer.AsSpan(0, count).Trim();
        return value.IsEmpty ? throw Invalid() : value.ToString();
    }

    private static string RequiredScalar(Dictionary<string, string> header, string name) =>
        header.TryGetValue(name, out var value) ? value : throw Invalid();

    private static DateOnly ReadDate(Dictionary<string, string> header, string field) => DateOnly.TryParseExact(RequiredScalar(header, field),
        DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : throw Invalid();

    private static ResearchFailure Arguments() =>
        new("invalid-parameters", ResearchMessages.Get(ResearchMessages.ItalyEcliArguments));

    private static ResearchFailure Invalid() =>
        new("invalid-italy-ecli-xml", ResearchMessages.Get(ResearchMessages.ItalyEcliXmlInvalid));

    [GeneratedRegex("\\AECLI:IT:COST:([0-9]{4}):([1-9][0-9]{0,3})\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EcliPattern();
}

internal sealed record ItalyEcliPreviewResult(string Proof, string Ecli, string Court, int Year, int Number,
    string DecisionType, DateOnly DecisionDate, DateOnly DepositDate, bool SourceDateConflict, string SourceUrl,
    string DatasetUrl, string License, string AnnualXmlSha256);
