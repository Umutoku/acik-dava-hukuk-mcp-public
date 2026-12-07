using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed partial class MebDirectProcurementClient(OfficialTransport transport, TimeProvider clock)
{
    internal const string Announcement = "announcement";
    internal const string ResultAnnouncement = "result-announcement";
    private const int MaximumBytes = 2 * 1024 * 1024;
    private const string PublisherPath = "https://" + ProcurementSources.DiyarbakirMebHost + "/www/";
    internal const string Publisher = "Diyarbakır İl Millî Eğitim Müdürlüğü";
    private static readonly Dictionary<string, MebDirectProcurementNotice> PublishedNotices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["26DT1643852"] = new("26DT1643852", Announcement,
            new(PublisherPath + "dogrudan-temin-duyurusu-il-milli-egitim-mudurlugu-donatim-mal-alimi/icerik/7288/tr")),
        ["22DT1219825"] = new("22DT1219825", ResultAnnouncement,
            new(PublisherPath + "dogrudan-temin-sonuc-duyurusu-il-milli-egitim-mudurlugu-mudurlugumuz-bunyesindeki-subelerin-ihtiyacinda-kullanilmak-uzere-16-kalem-toner-mal-alimi/icerik/4309"))
    };

    internal static bool IsRegistration(string value) => Registration().IsMatch(value);

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken cancellation)
    {
        if (!PublishedNotices.TryGetValue(request.Query, out var notice))
            throw new ResearchFailure("needs-review", ResearchMessages.Get(ResearchMessages.MebDirectProcurementCoverage));

        using var message = new HttpRequestMessage(HttpMethod.Get, notice.Address);
        message.Headers.Accept.ParseAdd(ProcurementSources.Html);
        var bytes = await transport.Fetch(message, MaximumBytes, ProcurementSources.Html, cancellation, authorize,
            RightsDecisionDocument.RequiresVerification);
        var document = MebDirectProcurementReader.Read(bytes, notice, clock.GetUtcNow());
        return new([document], 1, 1, SearchScope: ProcurementSources.MebNotice, HasMore: false);
    }

    [GeneratedRegex(@"\A[0-9]{2}DT[1-9][0-9]{0,8}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Registration();
}

internal sealed record MebDirectProcurementNotice(string Registration, string Kind, Uri Address);
