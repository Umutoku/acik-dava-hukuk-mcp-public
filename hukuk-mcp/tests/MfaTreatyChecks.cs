using System.Text;
using System.Text.Json;

using AcikDava.HukukMcp;

internal static class MfaTreatyChecks
{
    private const string RecordId = "88";
    private const string Term = "Lozan";
    private const string RecordBody = """
        <form method="post" id="form1" action="./detay.aspx?88">
          <ol><li><a href="files.ashx?77588">Selected attachment</a></li>
            <li><a href="https://example.invalid/files.ashx?77589">Outside attachment</a></li></ol>
          <div><h3>(LOZAN) Lozan Sulh Muahedenamesi</h3>
          <b>Türü: </b>Çok Taraflı<br><b>Tipi: </b>Muahedename<br>
          <b>Konuları: </b>Barış<br><b>İmza Yerleri ve Tarihleri: </b>Lozan ()<br>
          <b>Yürürlüğe Giriş Tarihi: </b>Türkiye onay belgelerini 31.03.1924 tarihinde tevdi etmiştir.<br>
          <b>Diğer Bilgiler: </b>Unreturned note<br><b>Uygun Bulma Kanunu</b><br>
          <b>Sayısı: </b>340<br><b>Resmi Gazete Tarihi: </b>23.08.1923<br><b>Düstur Kaydı: </b>III (5) 5<br>
          <b>Onaylama Kararnamesi</b><br><b>Düstur Kaydı: </b>III (5) 16<br>
          </div>
        </form>
        """;
    private const string FormStart = """
        <form method="post" id="form1" action="./">
          <input id="txtBasitSearch" name="txtBasitSearch" type="text" value="Lozan">
          <input id="btnBasitAra" name="btnBasitAra" type="submit" value="Basit Ara">
          <input name="__VIEWSTATE" type="hidden" value="state">
          <input name="__VIEWSTATEGENERATOR" type="hidden" value="generator">
          <input name="__EVENTVALIDATION" type="hidden" value="validation">
        """;
    private const string Results = """
          <div id="upPanel"><table id="grdAnlasma">
            <tr><td><a class="uaLink" href="/detay.aspx?88">Lozan Sulh Muahedenamesi</a></td></tr>
            <tr><td><a class="uaLink" href="/detay.aspx?111">Lozan Konferansının Sened-i Nihaisi</a></td></tr>
          </table></div></form>
        """;

    internal static void Run()
    {
        using var json = JsonDocument.Parse("""{"source":"mfa-treaties","query":"Lozan"}""");
        if (SearchRequest.Parse(json.RootElement).Query != Term)
            throw new InvalidOperationException("MFA search source is detached.");
        var fields = MfaTreatyPages.SearchFields(Utf8(FormStart + "</form>"), Term);
        if (fields.Count != 5 || fields["__VIEWSTATE"] != "state" || fields["txtBasitSearch"] != Term)
            throw new InvalidOperationException("MFA search lost required first-party form fields.");

        var rows = Search(Results);
        if (rows is not { ObservedCount: 2, Documents.Count: 1, HasPublisherPaging: false } ||
            rows.Documents[0].Url != "https://ua.mfa.gov.tr/detay.aspx?88")
            throw new InvalidOperationException("MFA result bounds or publisher route changed.");
        if (Search("<div id='upPanel'></div></form>").ObservedCount != 0)
            throw new InvalidOperationException("MFA empty results were not accepted.");

        var record = Detail(RecordBody);
        if (record is not { KararNo: RecordId, DecisionDate: "", Text: "", Sha256.Length: 64 } ||
            record.Details is not { } details || details["approvalLawNumber"] != "340" ||
            details["approvalLawDustur"] != "III (5) 5" || details["publisherAttachmentCount"] != "1" ||
            !details["reportedStatusNote"].Contains("tevdi", StringComparison.Ordinal) || details.ContainsKey("effectiveDate"))
            throw new InvalidOperationException("MFA treaty metadata, evidence or scope changed.");

        ExpectFailure(() => Detail(RecordBody.Replace("detay.aspx?88", "detay.aspx?89", StringComparison.Ordinal)));
        ExpectFailure(() => Detail(RecordBody.Replace("<b>Tipi: </b>", "<b>Türü: </b>", StringComparison.Ordinal)));
        ExpectFailure(() => Search(Results.Replace("href=\"/detay.aspx?111\"", "href=\"https://example.invalid/detay.aspx?111\"", StringComparison.Ordinal)));
        ExpectFailure(() => Search(Results.Replace("?111", "?88", StringComparison.Ordinal)));
        Console.WriteLine("MFA treaties OK · official WebForm, bounded index, exact record action and approval-law metadata");
    }

    private static MfaTreatyPages.SearchResults Search(string html) =>
        MfaTreatyPages.ParseSearch(Utf8(FormStart + html), Term, DateTimeOffset.UnixEpoch, 1);

    private static SearchDocument Detail(string html) =>
        MfaTreatyPages.ParseRecord(Utf8(html), RecordId, DateTimeOffset.UnixEpoch);

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static void ExpectFailure(Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == "source-changed") { return; }
        throw new InvalidOperationException("MFA fixture did not fail closed.");
    }
}
