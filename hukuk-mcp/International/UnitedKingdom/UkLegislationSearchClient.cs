using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class UkLegislationSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new UkLegislationSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate,
        Cache: SearchCacheFilters.All);

    internal const string Source = "uk-legislation";
    internal const string Scope = "uk-legislation-section";
    private const int MaxResponseBytes = 2 * 1024 * 1024;
    private const string XmlMediaType = "application/xml";

    internal static bool Supports(string? source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters())
            throw new ResearchFailure("unsupported-filter", ResearchMessages.Get(ResearchMessages.UkLegislationFilters));
        UkLegislationSection.Parse(query);
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        Validate(request.Source, request.Query, request.Page, request.Filters);
        var section = UkLegislationSection.Parse(request.Query);
        if (section.Date > DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime))
            throw UkLegislationSection.InvalidQuery();

        using var message = new HttpRequestMessage(HttpMethod.Get, section.XmlAddress);
        message.Headers.Accept.ParseAdd(XmlMediaType);
        var bytes = await transport.Fetch(message, MaxResponseBytes, XmlMediaType, cancellation, authorize);
        var (document, incomplete) = UkLegislationXml.Read(section, bytes, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: Scope, HasMore: false, IncompleteReason: incomplete);
    }
}

internal sealed partial record UkLegislationSection(string Year, string Number, string Provision, DateOnly? Date)
{
    internal const string DateFormat = "yyyy-MM-dd";
    private const string Enacted = "enacted";
    private static readonly DateOnly RevisedBaseDate = new(1991, 2, 1);
    private static readonly Uri Origin = new($"https://{OfficialBudgetHosts.UkLegislation}");

    internal string ActPath => $"/ukpga/{Year}/{Number}";
    internal string Identity => $"ukpga/{Year}/{Number}/section/{Provision}";
    internal string Edition => Date?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? Enacted;
    internal string EditionPath => $"/{Identity}/{Edition}";
    internal Uri EditionAddress => new(Origin, EditionPath);
    internal Uri XmlAddress => new(Origin, EditionPath + "/data.xml");

    internal static UkLegislationSection Parse(string query)
    {
        var match = SectionQuery().Match(query);
        if (!match.Success)
            throw InvalidQuery();

        var edition = match.Groups["edition"].Value;
        DateOnly? date = null;
        if (edition is not ("original" or Enacted))
        {
            if (!DateOnly.TryParseExact(edition, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) ||
                parsed < RevisedBaseDate)
                throw InvalidQuery();
            date = parsed;
        }

        return new(match.Groups["year"].Value, match.Groups["act"].Value,
            match.Groups["section"].Value.ToUpperInvariant(), date);
    }

    internal static ResearchFailure InvalidQuery() =>
        new("invalid-query", ResearchMessages.Get(ResearchMessages.UkLegislationQuery));

    [GeneratedRegex(@"\Aukpga/(?<year>(?:18|19|20)[0-9]{2})/(?<act>[1-9][0-9]{0,3})/section/(?<section>[1-9][0-9]{0,3}[A-Za-z]{0,3})[ ]*\|[ ]*(?<edition>original|enacted|[0-9]{4}-[0-9]{2}-[0-9]{2})\z", RegexOptions.CultureInvariant)]
    private static partial Regex SectionQuery();
}
