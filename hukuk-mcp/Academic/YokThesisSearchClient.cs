namespace AcikDava.HukukMcp;

internal sealed class YokThesisSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new YokThesisSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "yok-thesis";
    private const string Root = "https://" + OfficialBudgetHosts.YokThesis + "/UlusalTezMerkezi/";
    internal const string FormAction = "SearchTez";
    internal const string ResultPage = "tezSorguSonucYeni.jsp";
    internal const string SessionCookie = "JSESSIONID";
    internal const string Scope = "yok-ulusal-tez-merkezi-metadata";
    internal const string TitleScope = "yok-ulusal-tez-merkezi-title-metadata";
    internal const string DetailedTitleScope = "yok-ulusal-tez-merkezi-detailed-title-metadata";
    private const string NumberField = "8";
    private const string TitleField = "1";
    private const string Html = "text/html";
    private const string Pdf = "application/pdf";
    private const int MaximumBytes = 512 * 1024;
    private const int PdfLimit = 24 * 1024 * 1024;
    private const int CardLimit = 32 * 1024;
    internal static readonly Uri Home = new(Root);
    internal static readonly Uri DetailedHome = new(Home, "tarama.jsp");
    internal static readonly Uri Submit = new(Home, FormAction);
    internal static readonly Uri Result = new(Home, ResultPage);

    internal static bool Supports(string? source) => source == Source;

    internal static bool IsThesisNumber(string? query) =>
        query is { Length: >= 1 and <= 8 } && query[0] is >= '1' and <= '9' && query.All(char.IsAsciiDigit);

    internal static bool IsSupportedQuery(string? query) => IsThesisNumber(query) || YokThesisTitleQuery.Parse(query) is not null;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (!IsSupportedQuery(query))
            throw new ResearchFailure(OfficialSourceGuidance.ManualCode, ResearchMessages.Get(ResearchMessages.YokThesisNumber));
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.YokThesisFilters));
    }

    internal async Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken cancellation)
    {
        Validate(input.Source, input.Query, input.Page, input.Filters);
        var title = YokThesisTitleQuery.Parse(input.Query);
        var (page, _) = await FetchPage(input.Query, title, authorize, followups: 0, cancellation);
        var observedAt = clock.GetUtcNow();
        return title is null ? YokThesisMarkup.Read(page, input.Query, observedAt) : YokThesisMarkup.ReadTitle(page, title, observedAt);
    }

    internal async Task<(byte[] Bytes, int Pages)> Download(string number, CancellationToken cancellation)
    {
        if (!IsThesisNumber(number))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.YokThesisPdfArguments));
        var (page, session) = await FetchPage(number, null, null, followups: 2, cancellation);
        var record = YokThesisMarkup.Read(page, number, clock.GetUtcNow()).Documents.SingleOrDefault()
            ?? throw new ResearchFailure("not-found", ResearchMessages.Get(ResearchMessages.DocumentNotFound));
        var cardAddress = YokThesisPdfEvidence.CardAddress(page);
        var card = await Follow(cardAddress, CardLimit, Html);
        var download = YokThesisPdfEvidence.DownloadAddress(card);
        var pdf = await Follow(download, PdfLimit, Pdf);
        return (pdf, YokThesisPdfEvidence.Verify(pdf, record.Title, cancellation));

        async Task<byte[]> Follow(Uri address, int size, string media)
        {
            session.AllowFollowup(address);
            using var request = CreateRequest(HttpMethod.Get, address, media);
            request.Headers.Referrer = Result;
            return await RequestBudget.RunAfterSpacing(() =>
                transport.Fetch(request, size, media, cancellation,
                    requiresVerification: media == Html ? YokThesisMarkup.RequiresVerification : null,
                    formSession: session), clock, cancellation);
        }
    }

    private async Task<(byte[] Page, OfficialFormSession Session)> FetchPage(
        string query, YokThesisTitleQuery? title, Action? authorize, int followups, CancellationToken cancellation)
    {
        var home = title?.Advanced == true ? DetailedHome : Home;
        var field = title is null ? NumberField : TitleField;
        var session = new OfficialFormSession(home, Submit, Result, SessionCookie, followups);
        using var start = CreateRequest(HttpMethod.Get, home);
        var first = await Send(start);

        using var form = CreateRequest(HttpMethod.Post, Submit);
        if (title?.Advanced == true)
        {
            YokThesisDetailedForm.Validate(first, title);
            form.Content = YokThesisDetailedForm.Content(title);
        }
        else
        {
            YokThesisMarkup.ValidateHome(first, field);
            form.Content = new FormUrlEncodedContent([
                new("izin", "0"), new("tur", "0"), new("neden", title?.Phrase ?? query),
                new("islem", "1"), new("nevi", field), new("kaydet", "     Bul")
            ]);
        }
        form.Headers.Referrer = home;
        if ((await Follow(form)).Length != 0)
            throw YokThesisMarkup.Changed();

        using var result = CreateRequest(HttpMethod.Get, Result);
        result.Headers.Referrer = Submit;
        return (await Follow(result), session);

        Task<byte[]> Send(HttpRequestMessage request) =>
            transport.Fetch(request, MaximumBytes, Html, cancellation, authorize, YokThesisMarkup.RequiresVerification, formSession: session);
        Task<byte[]> Follow(HttpRequestMessage request) =>
            RequestBudget.RunAfterSpacing(() => Send(request), clock, cancellation);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, Uri address, string media = Html)
    {
        var request = new HttpRequestMessage(method, address);
        request.Headers.AcceptLanguage.ParseAdd("tr-TR");
        request.Headers.Accept.ParseAdd(media);
        return request;
    }

}
