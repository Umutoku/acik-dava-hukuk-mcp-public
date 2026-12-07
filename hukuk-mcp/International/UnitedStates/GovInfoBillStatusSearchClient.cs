using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class GovInfoBillStatusSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new GovInfoBillStatusSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "govinfo-bill-status";
    internal const string Scope = "govinfo-congressional-bill-status";
    internal const int MaxMetadataBytes = 2 * 1024 * 1024;
    private const string MediaType = "application/xml";

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.GovInfoBillStatusFilters));
        GovInfoBillStatusId.Parse(query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var id = GovInfoBillStatusId.Parse(request.Query);
        using var message = new HttpRequestMessage(HttpMethod.Get, id.StatusAddress);
        message.Headers.Accept.ParseAdd(MediaType);
        var bytes = await transport.Fetch(message, MaxMetadataBytes, MediaType, cancellation, authorize);
        var document = GovInfoBillStatusXml.Read(id, bytes, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: Scope, HasMore: false);
    }
}

internal sealed partial record GovInfoBillStatusId(string Congress, string BillType, string Number)
{
    internal const string Origin = "https://" + OfficialBudgetHosts.GovInfo;
    internal string Identifier => $"BILLSTATUS-{Congress}{BillType}{Number}";
    internal Uri StatusAddress => new($"{Origin}/bulkdata/BILLSTATUS/{Congress}/{BillType}/{Identifier}.xml");

    internal static GovInfoBillStatusId Parse(string query)
    {
        var match = Pattern().Match(query.ToUpperInvariant());
        if (!query.All(char.IsAscii) || !match.Success ||
            int.Parse(match.Groups["congress"].Value, System.Globalization.CultureInfo.InvariantCulture) < 108)
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.GovInfoBillStatusQuery));

        return new(match.Groups["congress"].Value, match.Groups["type"].Value.ToLowerInvariant(), match.Groups["number"].Value);
    }

    [GeneratedRegex(@"\ABILLSTATUS-(?<congress>[1-9][0-9]{2})(?<type>HR|S|HJRES|SJRES|HCONRES|SCONRES|HRES|SRES)(?<number>[1-9][0-9]{0,5})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}
