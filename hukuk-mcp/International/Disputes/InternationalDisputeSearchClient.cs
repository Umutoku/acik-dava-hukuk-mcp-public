using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class InternationalDisputeSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new InternationalDisputeSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string WtoSource = "wto-dispute";
    internal const string IcsidSource = "icsid-case";
    internal const string WipoSource = "wipo-udrp";
    internal const string WtoPath = "/english/tratop_e/dispu_e/";
    private const string IcsidAward = "award";
    private const string Html = "text/html";
    private const string Pdf = "application/pdf";
    private const int MaxHtmlBytes = 1024 * 1024;
    private const int MaxPdfBytes = 6 * 1024 * 1024;
    private static readonly Uri WtoOrigin = new($"https://{OfficialBudgetHosts.Wto}");
    private static readonly Uri IcsidOrigin = new($"https://{OfficialBudgetHosts.Icsid}");
    private static readonly Uri WipoOrigin = new($"https://{OfficialBudgetHosts.Wipo}");

    internal static bool Supports(string? source) => source is WtoSource or IcsidSource or WipoSource;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source)) return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.InternationalDisputeFilters));
        Parse(source, query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var lookup = Parse(request.Source, request.Query);
        using var message = CreateRequest(lookup.Url, lookup.Media);
        var bytes = await transport.Fetch(message, lookup.Media == Html ? MaxHtmlBytes : MaxPdfBytes, lookup.Media,
            cancellation, authorize, lookup.Media == Html ? RightsDecisionDocument.RequiresVerification : null);
        var date = clock.GetUtcNow();
        return request.Source switch
        {
            WtoSource when lookup.IsAward => InternationalDisputePdf.Wto(lookup, bytes, date, cancellation),
            WtoSource => InternationalDisputeHtml.WtoCase(lookup, bytes, date),
            IcsidSource => InternationalDisputeHtml.Icsid(lookup, bytes, date),
            _ => InternationalDisputePdf.Wipo(lookup, bytes, date, cancellation)
        };
    }

    private static HttpRequestMessage CreateRequest(Uri address, string media)
    {
        var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Accept.ParseAdd(media);
        return message;
    }

    internal static Lookup Parse(string source, string query)
    {
        var parts = query.Split('|', StringSplitOptions.TrimEntries);
        var number = parts[0].ToUpperInvariant();
        var selection = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
        if (parts.Length > 2 || parts.Length == 2 && selection.Length == 0)
            throw InvalidQuery();

        return source switch
        {
            WtoSource when WtoNumber().IsMatch(number) && selection.Length == 0 =>
                new(number, new Uri(WtoOrigin, WtoPath + $"cases_e/{number.ToLowerInvariant()}_e.htm"), Html, false),
            WtoSource when WtoNumber().IsMatch(number) && WtoFile().IsMatch(selection) &&
                selection.StartsWith(number[2..] + "-", StringComparison.Ordinal) =>
                new(number, new Uri(WtoOrigin, WtoPath + selection), Pdf, true),
            IcsidSource when IcsidNumber().IsMatch(number) && selection is "" or IcsidAward =>
                new(number, new Uri(IcsidOrigin, "/cases/case-database/case-detail?CaseNo=" + Uri.EscapeDataString(number)),
                    Html, selection == IcsidAward),
            WipoSource when UdrpNumber().IsMatch(number) && selection.Length == 0 =>
                new(number, new Uri(WipoOrigin, $"/amc/en/domains/decisions/pdf/{number[1..5]}/{number.ToLowerInvariant()}.pdf"), Pdf, false),
            _ => throw InvalidQuery()
        };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.InternationalDisputeResponse));

    private static ResearchFailure InvalidQuery() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.InternationalDisputeQuery));

    internal sealed record Lookup(string Number, Uri Url, string Media, bool IsAward);

    [GeneratedRegex(@"\ADS[1-9][0-9]{0,3}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex WtoNumber();

    [GeneratedRegex(@"\A[1-9][0-9]{0,3}-[0-9]{1,4}_e\.pdf\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex WtoFile();

    [GeneratedRegex(@"\AARB(?:\(AF\))?/[0-9]{2}/[1-9][0-9]{0,3}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IcsidNumber();

    [GeneratedRegex(@"\AD20[0-9]{2}-[0-9]{4,5}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex UdrpNumber();
}
