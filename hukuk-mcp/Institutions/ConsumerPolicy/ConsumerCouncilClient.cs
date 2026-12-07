using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class ConsumerCouncilClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        Supports,
        static (services, request, authorize, cancellation) =>
            new ConsumerCouncilClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        Validate);

    internal const string Source = "consumer-council";
    internal const string Host = OfficialBudgetHosts.ConsumerCouncil;
    internal const string IndexUrl = "https://" + Host + "/yayinlar/tuketici-konsey-kararlari/tuketici-konseyi";
    private const int MaximumIndexBytes = 1024 * 1024;
    private const int MaximumDocumentBytes = 8 * 1024 * 1024;
    private static readonly Uri IndexAddress = new(IndexUrl);

    internal static bool Supports(string source) => source == Source;

    internal static void Validate(string source, string query, int page, SearchFilters filters)
    {
        if (!Supports(source))
            return;
        if (page != 1 || filters != new SearchFilters() || !CouncilQuery().IsMatch(SearchText.FoldTurkish(query)))
            throw new ResearchFailure("invalid-query", ResearchMessages.Get(ResearchMessages.ConsumerCouncilQuery));
    }

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        using var indexRequest = new HttpRequestMessage(HttpMethod.Get, IndexAddress);
        var html = await transport.Fetch(indexRequest, MaximumIndexBytes, "text/html", token, authorize);
        var query = CouncilQuery().Match(SearchText.FoldTurkish(request.Query));
        var matches = ConsumerCouncilIndex.Read(html, IndexAddress)
            .Where(entry => entry.Year == query.Groups["year"].Value || entry.Number == query.Groups["number"].Value)
            .ToArray();
        if (matches.Length == 0)
            return new SearchPage([], 0, 1, SearchScope: Source);
        if (matches.Length != 1)
            throw Changed();

        var meeting = matches[0];
        if (meeting.Format == ConsumerCouncilIndex.LegacyWord)
            return new SearchPage([Record(meeting)], 1, 1, SearchScope: Source,
                IncompleteReason: ResearchMessages.Get(ResearchMessages.ConsumerCouncilLegacy));

        using var documentRequest = new HttpRequestMessage(HttpMethod.Get, meeting.Address);
        var media = meeting.Format == ConsumerCouncilIndex.Pdf
            ? "application/pdf"
            : "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        var bytes = await transport.FetchFollowing(IndexAddress, documentRequest, MaximumDocumentBytes, media, token);
        var publication = ConsumerCouncilPublication.Read(meeting, bytes, token);
        return new SearchPage([Record(meeting, publication)], 1, 1, SearchScope: Source);
    }

    private SearchDocument Record(ConsumerCouncilMeeting meeting, ConsumerCouncilPublication? publication = null)
    {
        var date = publication?.MeetingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
        var details = new Dictionary<string, string>
        {
            ["meetingNumber"] = meeting.Number,
            ["meetingYear"] = meeting.Year,
            ["documentType"] = publication?.DocumentType ?? "index-listed-council-publication",
            ["bindingLevel"] = "advisory",
            ["legalBasis"] = "6502/64",
            ["format"] = meeting.Format,
            ["indexUrl"] = IndexUrl
        };
        if (publication is not null)
            details["meetingDate"] = date;
        return new SearchDocument($"{Source}:{meeting.Year}:{meeting.Number}", Source, meeting.Title,
            meeting.Address.AbsoluteUri, "", "", meeting.Number, date, clock.GetUtcNow(),
            publication?.Sha256 ?? "")
        {
            Details = details
        };
    }

    internal static ResearchFailure Changed() =>
        new("source-changed", ResearchMessages.Get(ResearchMessages.ConsumerCouncilUnverified));

    [GeneratedRegex(@"\A(?:(?<year>[1-9][0-9]{3})|toplanti\s+(?<number>[1-9][0-9]{0,2}))\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex CouncilQuery();
}
