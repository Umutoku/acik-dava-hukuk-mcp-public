using System.Text;
using AcikDava.HukukMcp;

internal static class AgencyDecisionChecks
{
    private const string DecisionId = "86b560e4-d81c-405e-aedb-e61ce96b40f1";
    private const string CompetitionRecord = """
        <div id="kararList">
            <table class="table yantablo1"><tr><th>Yayımlanma Tarihi :</th><td>29.4.2025</td>
            <th>Karar Sayısı :</th><td>24-27/653-272</td></tr>
            <tr><th>Karar Tarihi :</th><td>27.6.2024</td><th>Karar Türü :</th><td>Diğer</td></tr>
            <tr><td><a href="/Karar?kararId=86b560e4-d81c-405e-aedb-e61ce96b40f1">Başvuru konusu</a></td></tr></table>
            <div class="yazi01">Toplam : 1</div>
        </div>
        """;
    private const string SummaryRecord = """
        <main><div class="search__title">Toplam: 1 sonuç bulundu.</div>
          <section class="members"><div class="members__item-meta">
            <h2>Çerezler hakkında Kurulun 23/12/2022 tarihli ve 2022/1358 sayılı Karar Özeti</h2>
            <a class="read-more" href="/Icerik/7595/2022-1358">Devamını Gör</a>
          </div></section>
        </main>
        """;

    internal static void Run()
    {
        var competition = AgencyDecisionSearchClient.Competition;
        var request = new SearchRequest(competition, "24-27/653-272", 1, new());
        var directoryUrl = AgencyDecisionSearchClient.DirectoryUrl(request, true);
        var record = AgencyDecisionDirectory.ReadCompetition(Bytes(CompetitionRecord), directoryUrl).Entries.Single();
        if (record.Number != request.Query || record.Date != "2024-06-27" || record.PublishedOn != "2025-04-29" ||
            record.Document.AbsoluteUri != OfficialInstitutionAddresses.OfficialPublicUrl("competition", DecisionId) ||
            !directoryUrl.Query.Contains("KararSayisi=24-27%2F653-272", StringComparison.Ordinal))
            throw new InvalidOperationException("Competition decision index did not verify.");

        var page = AgencyDecisionDirectory.ReadCompetition(Bytes(CompetitionRecord
            .Replace("<th>Yayımlanma Tarihi :</th><td>29.4.2025</td>", "", StringComparison.Ordinal)
            .Replace("<th>Karar Türü :</th><td>Diğer</td>", "", StringComparison.Ordinal)
            .Replace("Toplam : 1", """Toplam : 2 <div class="pagination"><a href="/tr/Kararlar?page=2">2</a></div>""",
                StringComparison.Ordinal)), directoryUrl);
        if (page.Entries.Single() is not { PublishedOn: null, DecisionType: null } || !page.HasMore)
            throw new InvalidOperationException("Competition optional fields or official pagination did not verify.");

        var kvkk = AgencyDecisionSearchClient.Kvkk;
        request = new SearchRequest(kvkk, "2022/1358", 1, new());
        directoryUrl = AgencyDecisionSearchClient.DirectoryUrl(request, true);
        record = AgencyDecisionDirectory.ReadKvkk(Bytes(SummaryRecord), directoryUrl).Entries.Single();
        if (record.Number != request.Query || record.Date != "2022-12-23" ||
            record.Document.AbsoluteUri != OfficialInstitutionAddresses.OfficialPublicUrl("kvkk", "7595/2022-1358") ||
            !directoryUrl.Query.Contains("parent=5406&q=2022%2F1358", StringComparison.Ordinal))
            throw new InvalidOperationException("KVKK published decision summary index did not verify.");

        var changed = AgencyDecisionDirectory.ReadKvkk(Bytes(SummaryRecord.Replace("/Icerik/7595/2022-1358",
            "https://example.invalid/Icerik/7595/2022-1358", StringComparison.Ordinal)), directoryUrl);
        if (!changed.Incomplete || changed.Entries.Count != 0)
            throw new InvalidOperationException("The KVKK reader accepted a link outside the institution.");

        Console.WriteLine("Agency decisions OK · official form fields · decision vs publication date · same-origin document identity");
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);
}
