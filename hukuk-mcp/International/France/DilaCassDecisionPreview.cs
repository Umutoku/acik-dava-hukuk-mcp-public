using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal static partial class DilaCassDecisionPreview
{
    internal const string Command = "dila-cass-decision-preview";
    private const string ApproveXml = "--approve-xml";
    private const string ApproveArchive = "--approve-cass-archive";
    private const string Id = "--id";
    private const string Court = "Cour de cassation";
    private const string PublisherDataset = "https://www.data.gouv.fr/datasets/cass";
    private const string PublisherArchive = "https://echanges.dila.gouv.fr/OPENDATA/CASS/";
    private const string PublisherDecisions = "https://www.legifrance.gouv.fr/juri/id/";
    private const string Evidence = "approved-local-dila-cass-xml";
    private const int MaximumXmlBytes = 2 * 1024 * 1024;
    private const int MaximumDockets = 200;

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

    internal static DilaCassDecisionResult Preview(string[] args)
    {
        if (args is not [Command, var approval, var path, Id, var id] || approval is not (ApproveXml or ApproveArchive) ||
            !DilaTarArchive.IsApprovedPath(path, approval == ApproveXml ? ".xml" : ".tar.gz") || !DecisionId().IsMatch(id))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.DilaCassPreviewArguments));

        try
        {
            if (approval == ApproveXml)
                return Read(LocalEvidenceFile.ReadFile(Path.GetFullPath(path), MaximumXmlBytes, CancellationToken.None), id);
            using var archive = new DilaTarArchive(path, DilaArchiveKind.Cass);
            var bytes = archive.ReadXml(id, MaximumXmlBytes) ?? throw new ResearchFailure("missing-cass-decision",
                ResearchMessages.Get(ResearchMessages.DilaCassMissingArchiveDecision));
            return Read(bytes, id) with
            {
                Proof = "approved-local-dila-cass-tar-gz",
                Archive = new(archive.FileName, archive.ReleaseTimestamp, PublisherArchive + archive.FileName)
            };
        }
        catch (XmlException)
        {
            throw Invalid();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    private static DilaCassDecisionResult Read(byte[] bytes, string id)
    {
        using var input = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaximumXmlBytes
        });
        var root = XDocument.Load(reader).Root;
        if (root?.Name != "TEXTE_JURI_JUDI")
            throw Invalid();

        var meta = Required(root, "META");
        var common = Required(meta, "META_COMMUN");
        if (Scalar(common, "ID") != id)
            throw new ResearchFailure("dila-cass-identity-unverified", ResearchMessages.Get(ResearchMessages.DilaCassPreviewIdentity));
        if (Scalar(common, "ORIGINE") != "JURI" || Scalar(common, "NATURE") != "ARRET")
            throw Invalid();

        var specific = Required(meta, "META_SPEC");
        var jurisprudence = Required(specific, "META_JURI");
        if (Scalar(jurisprudence, "JURIDICTION") != Court ||
            !DateOnly.TryParseExact(Scalar(jurisprudence, "DATE_DEC"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw Invalid();

        var judiciary = Required(specific, "META_JURI_JUDI");
        var chamber = Scalar(judiciary, "FORMATION");
        if (!Formation().IsMatch(chamber))
            throw Invalid();
        var numbers = Required(judiciary, "NUMEROS_AFFAIRES").Elements("NUMERO_AFFAIRE").Take(MaximumDockets + 1)
            .Select(Scalar).ToArray();
        if (numbers.Length is < 1 or > MaximumDockets || numbers.Any(number => !Docket().IsMatch(number)) ||
            numbers.Distinct(StringComparer.Ordinal).Count() != numbers.Length)
            throw Invalid();

        return new(Evidence, id, Court, date, chamber, numbers, PublisherDecisions + id, PublisherDataset,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private static XElement Required(XElement parent, string name) => parent.Elements(name).Take(2).ToArray() is [var child]
        ? child : throw Invalid();

    private static string Scalar(XElement parent, string name) => Scalar(Required(parent, name));

    private static string Scalar(XElement element) => !element.HasElements ? element.Value.Trim() : throw Invalid();

    private static ResearchFailure Invalid() =>
        new("invalid-dila-cass-xml", ResearchMessages.Get(ResearchMessages.DilaCassPreviewInvalid));

    [GeneratedRegex("\\AJURITEXT[0-9]{12}\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionId();

    [GeneratedRegex("\\A[A-Z][A-Z0-9_]{2,79}\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Formation();

    [GeneratedRegex("\\A[0-9]{2}-[0-9]{2}\\.?[0-9]{3}\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Docket();
}

internal sealed record DilaCassDecisionResult(string Proof, string Id, string Court, DateOnly DecisionDate,
    string Formation, IReadOnlyList<string> DocketNumbers, string SourceUrl, string DatasetUrl, string Sha256,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DilaArchiveOrigin? Archive = null);
