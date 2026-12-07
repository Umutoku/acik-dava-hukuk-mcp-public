using System.Globalization;
using System.Text;
using AngleSharp.Html.Parser;

namespace AcikDava.HukukMcp;

internal sealed class BulletinArchiveClient(OfficialTransport transport, TimeProvider clock)
{
    private const string Form = "form#aspnetForm";
    private const string HiddenInputs = Form + " input[type=hidden][name]";
    private const string ControlPrefix = "ctl00$ContentPlaceHolder1$";
    private const string TypeField = ControlPrefix + "ddlstBxIhaleTur";
    private const string DateField = ControlPrefix + "etBultenTarihi$EkapTakvimTextBox_etBultenTarihi";
    private const string DownloadTarget = ControlPrefix + "btnYukle";
    private const int FormLimit = 512 * 1024;
    private static readonly HashSet<string> FormState = ["__PIT", "__PITC", "__EVENTVALIDATION", "__VIEWSTATE", "__VIEWSTATEGENERATOR"];

    internal async Task<SearchPage> Search(SearchRequest request, Action authorize, CancellationToken token)
    {
        SearchRequest.TryDate(request.Query, out var date);
        var type = BulletinType.Read(request.Filters.ProcurementType)!;
        var bytes = await Download(date, type, authorize, token);
        return new BulletinArchiveReader(clock).Read(bytes, request, date, type, token);
    }

    internal async Task<byte[]> Download(DateOnly date, BulletinType type, Action authorize, CancellationToken token)
    {
        using var get = new HttpRequestMessage(HttpMethod.Get, ProcurementSources.BulletinForm);
        var html = await transport.Fetch(get, FormLimit, ProcurementSources.Html, token, authorize);
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(html));
        if (document.QuerySelector(Form + " select")?.GetAttribute("name") != TypeField ||
            document.QuerySelector(Form + " [id$='btnYukle']") is null)
            throw BulletinArchiveReader.InvalidResponse();

        var fields = document.QuerySelectorAll(HiddenInputs)
            .Where(node => FormState.Contains(node.GetAttribute("name")!))
            .Select(node => new KeyValuePair<string, string>(node.GetAttribute("name")!, node.GetAttribute("value") ?? ""))
            .ToList();
        if (!fields.Any(field => field.Key == "__EVENTVALIDATION") || !fields.Any(field => field.Key == "__PIT"))
            throw BulletinArchiveReader.InvalidResponse();
        fields.Add(new("__EVENTTARGET", DownloadTarget));
        fields.Add(new("__EVENTARGUMENT", ""));
        fields.Add(new(TypeField, type.Code));
        fields.Add(new(DateField, date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)));
        using var post = new HttpRequestMessage(HttpMethod.Post, ProcurementSources.BulletinForm)
        {
            Content = new FormUrlEncodedContent(fields)
        };
        post.Headers.Referrer = get.RequestUri;
        return await transport.FetchFollowing(get.RequestUri!, post, BulletinArchiveReader.ArchiveLimit, ProcurementSources.BulletinMedia,
            token, RequiresVerification);
    }

    private static bool RequiresVerification(byte[] bytes)
    {
        if (BulletinArchiveReader.IsArchive(bytes))
            return false;
        using var document = new HtmlParser().ParseDocument(Encoding.UTF8.GetString(bytes));
        return document.QuerySelector("input[type=password], iframe[src*='recaptcha'], .g-recaptcha") is not null;
    }
}
