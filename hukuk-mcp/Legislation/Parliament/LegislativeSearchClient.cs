using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class LegislativeSearchClient(OfficialTransport transport, TimeProvider clock)
{
    internal static SearchSource Registration { get; } = new(
        LegislativeQuery.Supports,
        static (services, request, authorize, cancellation) =>
            new LegislativeSearchClient(services.Transport, services.Clock).Search(request, authorize, cancellation),
        LegislativeQuery.Validate,
        Cache: SearchCacheFilters.All,
        ValidateSharedFilters: true);

    private const string Parliament = LegislativeSources.Parliament;
    private static readonly string[] BillColumns = ["donemiVeYasamaYili", "esasNo", "baskanligaGelisTarihi", "onergeninOzeti"];
    private static readonly string[] MinutesColumns = ["donemVeYasamaYili", "birlesimNo", "tarih", "sayfa", "onizleme"];

    internal Task<SearchPage> Search(SearchRequest input, Action authorize, CancellationToken token) => input.Source switch
    {
        GazetteArchiveClient.Source => new GazetteArchiveClient(transport, clock).Search(input, authorize, token),
        "tbmm-gerekce" => new ParliamentRationaleClient(transport, clock).Search(input, authorize, token),
        _ => FindParliament(input, authorize, token)
    };

    private async Task<SearchPage> FindParliament(SearchRequest input, Action authorize, CancellationToken token)
    {
        var minutes = input.Source == "tbmm-tutanak";
        var committee = input.Source == LegislativeSources.Committee;
        var columns = committee ? CommitteeReports.Columns : minutes ? MinutesColumns : BillColumns;
        var fields = new Dictionary<string, string>
        {
            ["draw"] = "1", ["start"] = ((input.Page - 1) * ParliamentRecords.PageSize).ToString(CultureInfo.InvariantCulture),
            ["length"] = ParliamentRecords.PageSize.ToString(CultureInfo.InvariantCulture)
        };
        for (var index = 0; index < columns.Length; index++)
        {
            fields[$"columns[{index}][data]"] = columns[index];
            fields[$"columns[{index}][name]"] = columns[index];
        }
        if (committee)
        {
            CommitteeReports.AddFields(fields, input.Query, input.Filters.Period);
        }
        else if (minutes)
        {
            fields["Kelime"] = input.Query;
            fields["YasamaDonemi"] = (input.Filters.Period ?? 28).ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            fields["TaksimNo"] = "2";
            fields["DonemYasamaYili"] = fields["TeklifSicil"] = fields["SonDurumu"] = Guid.Empty.ToString("D");
            fields["IlkImzaSahibi"] = "false";
            if (Regex.IsMatch(input.Query, @"\A2/[0-9]{1,8}\z"))
                fields["EsasNumarasi"] = input.Query[2..];
            else
                fields["MetinArama"] = input.Query;
        }
        if (SearchRequest.TryDate(input.Filters.From, out var from))
            fields["BaslangicTarihi"] = from.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        if (SearchRequest.TryDate(input.Filters.To, out var to))
            fields["BitisTarihi"] = to.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
        var endpoint = committee ? LegislativeSources.CommitteeEndpoint :
            Parliament + (minutes ? "/Tutanaklar/Tutanaklar-Sonuc-Sayfa" : "/Yasama/Kanun-Teklifleri-Sonuc-Sayfa");
        using var query = new FormUrlEncodedContent(fields);
        using var message = new HttpRequestMessage(HttpMethod.Get, endpoint + "?" + await query.ReadAsStringAsync(token));
        var bytes = await transport.Fetch(message, 1024 * 1024, "application/json", token, authorize);
        return ParliamentRecords.ReadPage(bytes, input, clock);
    }
}
