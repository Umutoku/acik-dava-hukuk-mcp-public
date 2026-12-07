using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal sealed partial class EcliBeSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new EcliBeSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "ecli-be";
    private const string Scope = "belgian-constitutional-ecli-metadata";
    private const string Court = "Cour constitutionnelle";
    private const string MediaType = "application/pdf";
    private const int MaxPdfBytes = 8 * 1024 * 1024;
    private const int FirstSupportedYear = 2022;
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-BE");

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        ParseIdentifier(query);
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.EcliBeFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var identifier = ParseIdentifier(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, Address(identifier));
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaxPdfBytes, MediaType, cancellation, authorize);
        var result = Parse(bytes, identifier, clock.GetUtcNow(), cancellation);
        return new([result], 1, 1, SearchScope: Scope, HasMore: false);
    }

    internal static Uri Address(string query) => Address(ParseIdentifier(query));

    private static Uri Address(Identifier id) => new(FormattableString.Invariant(
        $"https://{OfficialBudgetHosts.BelgianConstitutionalCourt}/public/f/{id.Year:D4}/{id.Year:D4}-{id.Number:D3}f.pdf"));

    internal static SearchDocument Parse(byte[] bytes, string query, DateTimeOffset observedAt) =>
        Parse(bytes, ParseIdentifier(query), observedAt, CancellationToken.None);

    private static SearchDocument Parse(byte[] bytes, Identifier id, DateTimeOffset observedAt, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!bytes.AsSpan().StartsWith("%PDF-"u8))
            throw Changed();

        string firstPage;
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            firstPage = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        }
        catch (Exception failure) when (failure is not (OperationCanceledException or OutOfMemoryException))
        {
            throw Changed();
        }
        cancellation.ThrowIfCancellationRequested();

        var text = RegulatorPublicationMarkup.Compact(firstPage);
        var heading = Heading().Match(text[..Math.Min(text.Length, 1800)]);
        var ecli = IdentifierPattern().Matches(firstPage).Select(match => match.Value).Distinct().ToArray();
        if (ecli is not [var printedId] || printedId != id.Value || !heading.Success ||
            !int.TryParse(heading.Groups["number"].Value, CultureInfo.InvariantCulture, out var number) || number != id.Number ||
            heading.Groups["year"].Value != id.Year.ToString("D4", CultureInfo.InvariantCulture) ||
            !DateOnly.TryParseExact(heading.Groups["date"].Value, "d MMMM yyyy", French, DateTimeStyles.None, out var date) || date.Year != id.Year)
            throw Changed();

        var docket = string.Join(", ", DocketNumber().Matches(heading.Groups["docket"].Value).Select(match => match.Value));
        var judgment = FormattableString.Invariant($"{id.Number}/{id.Year:D4}");
        var details = new Dictionary<string, string>
        {
            ["proof"] = "official-ecli-be-judgment-pdf",
            ["ecli"] = id.Value,
            ["country"] = "BE",
            ["courtCode"] = "GHCC",
            ["judgmentNumber"] = judgment,
            ["language"] = "fr",
            ["publicationStatus"] = "metadata-only"
        };
        return new($"{Source}:{id.Value}", Source, $"{Court} · {judgment}", Address(id).AbsoluteUri, Court, docket,
            id.Value, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), observedAt,
            Sha256: Convert.ToHexStringLower(SHA256.HashData(bytes))) { Details = details };
    }

    private static Identifier ParseIdentifier(string query)
    {
        var match = IdentifierPattern().Match(query);
        if (!match.Success || match.Length != query.Length ||
            !int.TryParse(match.Groups["year"].Value, CultureInfo.InvariantCulture, out var year) || year < FirstSupportedYear ||
            !int.TryParse(match.Groups["number"].Value, CultureInfo.InvariantCulture, out var number) || number == 0)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.EcliBeQuery));
        return new(query, year, number);
    }

    private static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.EcliBeResponse));

    [GeneratedRegex(@"\bECLI:BE:GHCC:(?<year>[0-9]{4}):ARR\.(?<number>[0-9]{3})\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IdentifierPattern();

    [GeneratedRegex(@"Cour constitutionnelle\s+Arrêt\s+n[°º]\s*(?<number>[0-9]{1,3})\s*/\s*(?<year>[0-9]{4})\s+du\s+(?<date>[0-9]{1,2}\s+\p{L}+\s+[0-9]{4})\s+Numéros?\s+du\s+rôle\s*:\s*(?<docket>[0-9]{1,8}(?:(?:\s*,\s*|\s+et\s+)[0-9]{1,8})*)\b",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Heading();

    [GeneratedRegex(@"[0-9]{1,8}", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DocketNumber();

    private sealed record Identifier(string Value, int Year, int Number);
}
