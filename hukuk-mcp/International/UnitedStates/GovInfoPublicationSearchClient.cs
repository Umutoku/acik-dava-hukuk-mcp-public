using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class GovInfoPublicationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new GovInfoPublicationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "govinfo-publication";
    internal const string Scope = "govinfo-publication-metadata";
    internal const int MaxMetadataBytes = 512 * 1024;
    private const string MediaType = "application/xml";

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.GovInfoPublicationFilters));
        if (GovInfoRecordLocator.Parse(query) is null && GovInfoConstitutionId.Parse(query) is null)
            GovInfoPublicationId.Parse(query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        if (GovInfoRecordLocator.Parse(request.Query) is { } record)
        {
            var manifest = await Fetch(record.MetadataAddress, GovInfoRecordMods.MaximumBytes, authorize, cancellation);
            var granule = GovInfoRecordMods.Read(record, manifest, clock.GetUtcNow());
            return new([granule], 1, 1, SearchScope: Scope, HasMore: false);
        }
        if (GovInfoConstitutionId.Parse(request.Query) is { } constitution)
        {
            var metadata = await Fetch(constitution.MetadataAddress, MaxMetadataBytes, authorize, cancellation);
            var edition = GovInfoConstitutionMods.Read(constitution, metadata, clock.GetUtcNow());
            return new([edition], 1, 1, SearchScope: Scope, HasMore: false);
        }
        var id = GovInfoPublicationId.Parse(request.Query);
        var bytes = await Fetch(id.MetadataAddress, MaxMetadataBytes, authorize, cancellation);
        var document = GovInfoPublicationMods.Read(id, bytes, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: Scope, HasMore: false);
    }

    private async Task<byte[]> Fetch(Uri address, int limit, Action authorize, CancellationToken cancellation)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Accept.ParseAdd(MediaType);
        return await transport.Fetch(message, limit, MediaType, cancellation, authorize);
    }
}

internal sealed partial record GovInfoPublicationId(
    string Package, string Collection, string Congress, string Number, string DocumentClass, string? Version)
{
    internal const string LawCollection = "PLAW";
    internal const string BillCollection = "BILLS";
    internal const string ReportCollection = "CRPT";
    internal const string CongressionalDocumentCollection = "CDOC";
    private const string TreatyDocumentClass = "TDOC";
    private const string Origin = "https://" + OfficialBudgetHosts.GovInfo;

    internal bool IsLaw => Collection == LawCollection;
    internal bool IsReport => Collection == ReportCollection;
    internal bool IsTreaty => Collection == CongressionalDocumentCollection && DocumentClass == TreatyDocumentClass;
    internal string ReportChamber => DocumentClass switch { "HRPT" => "HOUSE", "SRPT" => "SENATE", _ => "" };
    internal string ReportCitation => $"{(DocumentClass == "HRPT" ? "H." : "S.")} Rept. {Congress}-{Number}";
    internal string TreatyCitation => $"Treaty Doc. {Congress}-{Number}";
    internal Uri MetadataAddress => new($"{Origin}/metadata/pkg/{Package}/mods.xml");
    internal Uri DetailsAddress => new($"{Origin}/app/details/{Package}");
    internal Uri RenditionAddress(string format, string extension) =>
        new($"{Origin}/content/pkg/{Package}/{format}/{Package}.{extension}");

    internal static GovInfoPublicationId Parse(string query)
    {
        if (query.Length is < 10 or > 32 || !query.All(char.IsAscii))
            throw Invalid();

        var canonical = query.ToUpperInvariant();
        var law = LawPattern().Match(canonical);
        if (law.Success)
        {
            var congress = law.Groups["congress"].Value;
            var number = law.Groups["number"].Value;
            return new($"{LawCollection}-{congress}publ{number}", LawCollection, congress, number, "PUBLIC", null);
        }
        var treaty = TreatyPattern().Match(canonical);
        if (treaty.Success)
        {
            var congress = treaty.Groups["congress"].Value;
            if (int.Parse(congress, CultureInfo.InvariantCulture) < 97)
                throw Invalid();
            var number = treaty.Groups["number"].Value;
            return new($"{CongressionalDocumentCollection}-{congress}tdoc{number}", CongressionalDocumentCollection,
                congress, number, TreatyDocumentClass, null);
        }
        var report = ReportPattern().Match(canonical);
        if (report.Success)
        {
            var congress = report.Groups["congress"].Value;
            if (int.Parse(congress, CultureInfo.InvariantCulture) < 104)
                throw Invalid();
            var kind = report.Groups["kind"].Value;
            var number = report.Groups["number"].Value;
            return new($"{ReportCollection}-{congress}{kind.ToLowerInvariant()}{number}", ReportCollection,
                congress, number, kind, null);
        }
        var bill = BillPattern().Match(canonical);
        if (!bill.Success) throw Invalid();
        var billCongress = bill.Groups["congress"].Value;
        var billType = bill.Groups["kind"].Value.ToLowerInvariant();
        var billNumber = bill.Groups["number"].Value;
        var version = bill.Groups["version"].Value.ToLowerInvariant();
        return new($"{BillCollection}-{billCongress}{billType}{billNumber}{version}", BillCollection,
            billCongress, billNumber, billType, version);
    }

    internal static string BillTypeLabel(string type) => type.ToUpperInvariant() switch
    {
        "HR" => "H.R.",
        "S" => "S.",
        "HJRES" => "H.J. Res.",
        "SJRES" => "S.J. Res.",
        "HCONRES" => "H. Con. Res.",
        "SCONRES" => "S. Con. Res.",
        "HRES" => "H. Res.",
        "SRES" => "S. Res.",
        _ => ""
    };

    private static ResearchFailure Invalid() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.GovInfoPublicationQuery));

    [GeneratedRegex(@"\APLAW-(?<congress>[1-9][0-9]{0,2})PUBL(?<number>[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LawPattern();

    [GeneratedRegex(@"\ACRPT-(?<congress>[1-9][0-9]{2})(?<kind>HRPT|SRPT)(?<number>[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ReportPattern();

    [GeneratedRegex(@"\ACDOC-(?<congress>[1-9][0-9]{1,2})TDOC(?<number>[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex TreatyPattern();

    [GeneratedRegex(@"\ABILLS-(?<congress>[1-9][0-9]{0,2})(?<kind>HR|S|HJRES|SJRES|HCONRES|SCONRES|HRES|SRES)(?<number>[1-9][0-9]{0,5})(?<version>[A-Z]{1,8})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex BillPattern();
}
