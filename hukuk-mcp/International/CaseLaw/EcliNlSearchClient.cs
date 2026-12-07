using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AcikDava.HukukMcp;

internal sealed class EcliNlSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EcliNlSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "ecli-nl";
    internal const string Scope = "dutch-ecli-metadata";
    private const string MediaType = "application/xml";
    private const string PublicationHost = "uitspraken.rechtspraak.nl";
    private const string LegacyPublicationHost = "deeplink.rechtspraak.nl";
    private const string PublicAccess = "public";
    private const int MaxMetadataBytes = 256 * 1024;
    private static readonly Regex Ecli = new(
        @"\AECLI:NL:[A-Z0-9]{1,7}:[0-9]{4}:[A-Z0-9.]{1,25}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XNamespace Terms = "http://purl.org/dc/terms/";
    private static readonly XNamespace CourtSchema = "http://psi.rechtspraak.nl/";

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!query.All(char.IsAscii) || !Ecli.IsMatch(query.ToUpperInvariant()))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliNlQuery));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliNlFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var identifier = request.Query.ToUpperInvariant();
        using var message = new HttpRequestMessage(HttpMethod.Get, MetadataAddress(identifier));
        message.Headers.Accept.ParseAdd(MediaType);
        var metadata = await transport.Fetch(message, MaxMetadataBytes, MediaType, cancellation, authorize);
        var document = Parse(metadata, identifier, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static Uri MetadataAddress(string identifier) =>
        new($"https://{OfficialBudgetHosts.RechtspraakData}/uitspraken/content?id={Uri.EscapeDataString(identifier)}&return=META");

    internal static SearchDocument Parse(byte[] bytes, string identifier, DateTimeOffset retrievedAt)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxMetadataBytes
        });
        XDocument response;
        try
        {
            response = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw Changed();
        }

        if (response.Root is not { } root || root.Name != "open-rechtspraak" ||
            root.Elements(Rdf + "RDF").Take(2).ToArray() is not [var records])
            throw Changed();
        var descriptions = records.Elements(Rdf + "Description").ToArray();
        if (descriptions.Where(row => row.Attribute(Rdf + "about") is null).Take(2).ToArray() is not [var record] ||
            Field(record, Terms + "identifier", required: true) != identifier ||
            Field(record, Terms + "accessRights", required: true) != PublicAccess)
            throw Changed();

        var date = IsoDate(Field(record, Terms + "date", required: true));
        if (date.Length == 0 || !date.AsSpan(0, 4).SequenceEqual(identifier.Split(':')[3]))
            throw Changed();

        var publication = descriptions.FirstOrDefault(row => HasVerifiedCourtLink(row, identifier));
        var court = Field(record, Terms + "creator", required: true);
        var docket = Field(record, CourtSchema + "zaaknummer");
        var publisher = Field(record, Terms + "publisher");
        var title = publication is null ? "" : Field(publication, Terms + "title");
        var publicationDate = publication is null ? "" : IsoDate(Field(publication, Terms + "issued"));
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-ecli-nl-rdf",
            ["ecli"] = identifier,
            ["country"] = "NL",
            ["coverage"] = Field(record, Terms + "coverage"),
            ["documentKind"] = Field(record, Terms + "type"),
            ["language"] = Field(record, Terms + "language"),
            ["publisher"] = publisher,
            ["publicationStatus"] = publication is null ? "metadata-only" : "official-publication-linked"
        };
        if (publicationDate.Length != 0)
            details["publicationDate"] = publicationDate;
        var address = publication is null
            ? MetadataAddress(identifier).AbsoluteUri
            : $"https://{PublicationHost}/details?id={Uri.EscapeDataString(identifier)}";
        return new($"{Source}:{identifier}", Source, title.Length == 0 ? $"{identifier} · {court}" : title,
            address, court, docket, identifier, date, retrievedAt) { Details = details };
    }

    private static bool HasVerifiedCourtLink(XElement row, string identifier) =>
        Field(row, Terms + "accessRights") == PublicAccess &&
        Field(row, Terms + "format") == "text/html" &&
        IsExactCourtLink((string?)row.Attribute(Rdf + "about"), identifier) &&
        IsExactCourtLink(Field(row, Terms + "identifier"), identifier);

    private static bool IsExactCourtLink(string? value, string identifier)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
            uri.Query.Length > 120)
            return false;

        var query = Uri.UnescapeDataString(uri.Query);
        return (uri.Host, uri.AbsolutePath) switch
        {
            (PublicationHost, "/details") => query == $"?id={identifier}",
            (LegacyPublicationHost, "/uitspraak") => query == $"?id={identifier}" || query == $"?lid={identifier}",
            _ => false
        };
    }

    private static string Field(XElement row, XName name, bool required = false)
    {
        var elements = row.Elements(name).Take(2).ToArray();
        if (elements.Length == 0 && !required)
            return "";
        if (elements is not [var element] || element.HasElements)
            throw Changed();
        var value = element.Value.Trim();
        if (value.Length > 512 || value.Any(char.IsControl) || (required && value.Length == 0))
            throw Changed();
        return value;
    }

    private static string IsoDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : "";

    private static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.EcliNlResponse));
}
