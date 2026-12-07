using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using AngleSharp.Html.Parser;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static class PublicationRecords
{
    internal static string? TbmmUrl(string id) =>
        id.Length == 36 && Guid.TryParseExact(id, "D", out var key)
            ? "https://www.tbmm.gov.tr/Yasama/Kanun/" + key.ToString("D") : null;

    internal static string? TcmbUrl(string id)
    {
        if (!TryRateId(id, out var day, out _))
        {
            return null;
        }
        return "https://www.tcmb.gov.tr/kurlar/" + day.ToString("yyyyMM/ddMMyyyy", CultureInfo.InvariantCulture) + ".xml";
    }

    internal static bool TryRateId(string id, out DateOnly day, out string currency)
    {
        var parts = id.Split(' ');
        currency = parts.Length == 2 ? parts[1] : "";
        day = default;
        return Regex.IsMatch(currency, @"\A[A-Z]{3}\z") && SearchRequest.TryDate(parts[0], out day);
    }

    internal static OfficialPublicDocument ReadTbmm(byte[] bytes, string address)
    {
        using var html = new HtmlParser().ParseDocument(new UTF8Encoding(false, true).GetString(bytes));
        string Find(string label)
        {
            foreach (var row in html.QuerySelectorAll("tr"))
            {
                var cells = row.QuerySelectorAll("th, td");
                if (cells.Length == 2 && Normalize(cells[0].TextContent) == label)
                {
                    return Normalize(cells[1].TextContent);
                }
            }
            throw Unrecognized();
        }

        var number = Find("Kanun Numarası");
        var issue = Find("Resmi Gazete Numarası");
        if (!Regex.IsMatch(number, @"\A[1-9][0-9]{0,5}\z") || !Regex.IsMatch(issue, @"\A[1-9][0-9]{0,5}\z"))
        {
            throw Unrecognized();
        }

        return new(SafeCourtTitle(Find("Başlığı")), "enacted-law-metadata", number,
            Date(Find("Kabul Tarihi"), ["dd/MM/yyyy", "d/M/yyyy"]), "TUR", "tbmm-adopted-text-metadata", "", address)
        {
            Details = new Dictionary<string, string>
            {
                ["gazetteDate"] = Date(Find("Resmi Gazete Tarihi"), ["dd/MM/yyyy", "d/M/yyyy"]),
                ["gazetteNumber"] = issue
            }
        };
    }

    internal static OfficialPublicDocument ReadRate(byte[] bytes, string id, string address)
    {
        if (!TryRateId(id, out var day, out var currency))
        {
            throw Unrecognized();
        }

        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 128 * 1024
        });
        var root = XDocument.Load(reader).Root;
        var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (root?.Name != "Tarih_Date" || Date((string?)root.Attribute("Tarih") ?? "", ["dd.MM.yyyy"]) != date)
        {
            throw Unrecognized();
        }

        var row = root.Elements("Currency").SingleOrDefault(item => (string?)item.Attribute("CurrencyCode") == currency)
            ?? throw new ResearchFailure("not-found", "Bu gün ve döviz kodu için gösterge kuru bulunamadı.");
        string Rate(string key)
        {
            var value = row.Element(key)?.Value.Trim();
            return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) && number > 0
                ? value! : throw Unrecognized();
        }

        return new("TCMB · " + currency, "fx-observation", currency, date, "", "indicative-exchange-rate", "", address)
        {
            Details = new Dictionary<string, string>
            {
                ["unit"] = Rate("Unit"),
                ["forexBuying"] = Rate("ForexBuying"),
                ["forexSelling"] = Rate("ForexSelling")
            }
        };
    }

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd(':');
}
