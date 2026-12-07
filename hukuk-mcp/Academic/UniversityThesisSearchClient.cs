using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal sealed partial class UniversityThesisSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new UniversityThesisSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Ankara = "ankara-university-thesis";
    internal const string Hacettepe = "hacettepe-thesis";
    private const string MediaType = "text/xml";
    private const string Verb = "GetRecord";
    private const string MetadataPrefix = "oai_dc";
    private const string OpenAccess = "openAccess";
    private const string EuropeanSemantics = "info:eu-repo/semantics/";
    private const int MaximumBytes = 128 * 1024;
    private static readonly XNamespace Oai = "http://www.openarchives.org/OAI/2.0/";
    private static readonly XNamespace OaiDc = "http://www.openarchives.org/OAI/2.0/oai_dc/";
    private static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";
    private static readonly Repository AnkaraRepository = new(Ankara, OfficialBudgetHosts.AnkaraUniversityRepository,
        "20.500.12575/", "ankara-university-open-thesis-metadata", "official-ankara-university-oai-dc",
        ResearchMessages.AnkaraUniversityThesisQuery, ResearchMessages.AnkaraUniversityThesisFilters,
        ResearchMessages.AnkaraUniversityThesisResponse, TermPrefix: "", RequiredPublisher: "Ankara Üniversitesi");
    private static readonly Repository HacettepeRepository = new(Hacettepe, OfficialBudgetHosts.HacettepeRepository,
        "11655/", "hacettepe-open-thesis-metadata", "official-hacettepe-oai-dc",
        ResearchMessages.HacettepeThesisQuery, ResearchMessages.HacettepeThesisFilters,
        ResearchMessages.HacettepeThesisResponse, TermPrefix: EuropeanSemantics, RequiredPublisher: null);

    internal static bool Supports(string? source) => source is Ankara or Hacettepe;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (For(source) is not { } repository)
            return;
        if (!query.StartsWith(repository.HandlePrefix, StringComparison.Ordinal) ||
            !HandleSuffixPattern().IsMatch(query[repository.HandlePrefix.Length..]))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(repository.QueryMessage));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(repository.FilterMessage));
    }

    internal static Uri Address(string source, string handle) =>
        RequireRepository(source).Address(handle);

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var repository = RequireRepository(request.Source);
        using var message = new HttpRequestMessage(HttpMethod.Get, repository.Address(request.Query));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaximumBytes, MediaType, cancellation, authorize);
        var document = Parse(bytes, repository, request.Query, clock.GetUtcNow());
        return document is null ? new([], 0, 1, SearchScope: repository.Scope, HasMore: false)
            : new([document], 1, 1, SearchScope: repository.Scope, HasMore: false);
    }

    internal static SearchDocument? Parse(byte[] bytes, string source, string handle, DateTimeOffset observedAt) =>
        Parse(bytes, RequireRepository(source), handle, observedAt);

    private static SearchDocument? Parse(byte[] bytes, Repository repository, string handle, DateTimeOffset observedAt)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaximumBytes
            });
            var root = XDocument.Load(reader).Root;
            if (root?.Name != Oai + "OAI-PMH")
                throw repository.Changed();

            var request = Unique(root, Oai + "request", repository);
            var recordId = repository.RecordId(handle);
            if ((string?)request.Attribute("verb") != Verb || (string?)request.Attribute("metadataPrefix") != MetadataPrefix ||
                (string?)request.Attribute("identifier") != recordId || request.Value.Trim() != repository.Endpoint)
                throw repository.Changed();

            var errors = root.Elements(Oai + "error").ToArray();
            if (errors.Length != 0)
            {
                if (errors.Length == 1 && (string?)errors[0].Attribute("code") == "idDoesNotExist" && root.Element(Oai + Verb) is null)
                    return null;
                throw repository.Changed();
            }

            var record = Unique(Unique(root, Oai + Verb, repository), Oai + "record", repository);
            var header = Unique(record, Oai + "header", repository);
            if (Unique(header, Oai + "identifier", repository).Value.Trim() != recordId)
                throw repository.Changed();
            var status = (string?)header.Attribute("status");
            if (status == "deleted" && record.Element(Oai + "metadata") is null)
                return null;
            if (status is not null)
                throw repository.Changed();

            var metadata = Unique(Unique(record, Oai + "metadata", repository), OaiDc + "dc", repository);
            var fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(record.ToString(SaveOptions.DisableFormatting))));
            return ReadMetadata(metadata, repository, handle, observedAt, fingerprint);
        }
        catch (XmlException)
        {
            throw repository.Changed();
        }
    }

    private static SearchDocument? ReadMetadata(XElement metadata, Repository repository, string handle, DateTimeOffset observedAt, string fingerprint)
    {
        var type = SingleField(metadata, "type");
        var rights = SingleField(metadata, "rights");
        if (type is null || rights is null)
            throw repository.Changed();
        if (!type.StartsWith(repository.TermPrefix, StringComparison.Ordinal) || rights != repository.TermPrefix + OpenAccess)
            return null;
        var documentType = type[repository.TermPrefix.Length..];
        if (documentType is not ("masterThesis" or "doctoralThesis" or "bachelorThesis" or "thesis"))
            return null;

        var title = Values(metadata, "title").FirstOrDefault();
        var publisher = SingleField(metadata, "publisher");
        if (!IsSafeText(title, 400) || !IsSafeText(publisher, 250) ||
            (repository.RequiredPublisher is { } required && !publisher!.Contains(required, StringComparison.OrdinalIgnoreCase)) ||
            !Values(metadata, "identifier").Any(value => value == $"http://hdl.handle.net/{handle}" || value == $"https://hdl.handle.net/{handle}"))
            throw repository.Changed();

        var years = Values(metadata, "date").Where(IsPublicationYear).ToArray();
        if (years.Length > 1)
            throw repository.Changed();

        var details = new Dictionary<string, string>
        {
            ["proof"] = repository.Proof,
            ["publisher"] = publisher!,
            ["handle"] = handle,
            ["documentType"] = documentType,
            ["rights"] = rights,
            ["publicationStatus"] = "metadata-only"
        };
        if (years.Length == 1)
            details["publicationYear"] = years[0];
        var language = SingleField(metadata, "language");
        if (language is { Length: 2 or 3 } && language.All(char.IsAsciiLetterLower))
            details["language"] = language;

        return new($"{repository.Source}:{handle}", repository.Source, title!, $"https://hdl.handle.net/{handle}", "", "", handle, "", observedAt,
            fingerprint) { Details = details };
    }

    private static XElement Unique(XElement parent, XName name, Repository repository) =>
        parent.Elements(name).Take(2).ToArray() is [var element] ? element : throw repository.Changed();

    private static string? SingleField(XElement metadata, string name) =>
        Values(metadata, name).Take(2).ToArray() is [var value] ? value : null;

    private static IEnumerable<string> Values(XElement parent, string name) => parent.Elements(Dc + name)
        .Where(element => !element.HasElements).Select(element => element.Value.Trim()).Where(value => value.Length != 0)
        .Distinct(StringComparer.Ordinal);

    private static bool IsSafeText(string? value, int maximumLength) =>
        value is { Length: > 0 } && value.Length <= maximumLength && !value.Any(char.IsControl);

    private static bool IsPublicationYear(string value) => value.Length == 4 &&
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= 1800 and <= 9999;

    private static Repository? For(string? source) => source switch
    {
        Ankara => AnkaraRepository,
        Hacettepe => HacettepeRepository,
        _ => null
    };

    private static Repository RequireRepository(string source) =>
        For(source) ?? throw new ArgumentOutOfRangeException(nameof(source));

    private sealed record Repository(string Source, string Host, string HandlePrefix, string Scope, string Proof,
        string QueryMessage, string FilterMessage, string ResponseMessage, string TermPrefix, string? RequiredPublisher)
    {
        internal string Endpoint => $"https://{Host}/server/oai/request";
        internal string RecordId(string handle) => $"oai:{Host}:{handle}";
        internal Uri Address(string handle) =>
            new($"{Endpoint}?verb={Verb}&metadataPrefix={MetadataPrefix}&identifier={Uri.EscapeDataString(RecordId(handle))}");
        internal ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResponseMessage));
    }

    [GeneratedRegex(@"\A[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex HandleSuffixPattern();
}
