using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class MevzuatSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Source = "kanun";

    internal static SearchSource Registration { get; } = new(
        static source => source == Source,
        static (services, request, authorize, cancellation) =>
            new MevzuatSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation, services.KnownPdf),
        Validate,
        AcceptsLawNumber: true);

    private static void Validate(string source, string query, int page, SearchFilters filters)
    {
        var request = new SearchRequest(source, query, page, filters);
        if (filters.LawNumber is { } law && (request.SearchIn is not ("content" or StatuteTopic.Mode) || request.LegislationType != "kanun" ||
            page != 1 || !Regex.IsMatch(law, @"\A[1-9][0-9]{0,5}\z") || !string.IsNullOrEmpty(filters.EffectiveOn)))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.InvalidArticleSearch));
        if (request.LawLocator?.Number is not null && page != 1)
            throw new ResearchFailure("invalid-query", "Kanun numarası ve madde sorgularında yalnız ilk sayfa desteklenir.");
        if (request.LawLocator is null && (query.Length < 2 || !query.Any(char.IsLetterOrDigit)))
            throw new ResearchFailure("invalid-query", "İçerik veya ikincil mevzuat araması için bir ifade girin.");
    }

    private Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token, string? knownPdf)
    {
        var law = request.LawLocator;
        if (request.Filters.LawNumber is { } selectedLaw)
            return FindLaw(selectedLaw, null, knownPdf, authorize, token, request.Query, request.SearchIn == StatuteTopic.Mode);
        return law?.Number is { } number
            ? FindLaw(number, law.Article, knownPdf, authorize, token)
            : new OfficialLegislationClient(transport, clock).Find(request, authorize, token);
    }

    private async Task<SearchPage> FindLaw(
        string number, string? article, string? knownPdf, Action authorize, CancellationToken token,
        string? contentQuery = null, bool topic = false)
    {
        var address = knownPdf ?? OfficialLegislationClient.DefaultPdfAddress(number);
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        var bytes = await transport.Fetch(message, 12 * 1024 * 1024, "application/pdf", token, authorize);
        return StatutePdfEvidence.Read(bytes, address, number, article, contentQuery, clock, token, topic);
    }
}
