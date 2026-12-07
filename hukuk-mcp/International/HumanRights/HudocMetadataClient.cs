using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static class HudocMetadataClient
{
    const string HudocFeed = "https://hudoc.echr.coe.int/app/transform/rss";
    const string ApplicationPattern = @"[1-9][0-9]{0,5}/[0-9]{2}";
    const string PressPattern = @"003-[0-9]{1,9}-[0-9]{1,9}";
    const string HudocIdentifierPattern = @"(?:" + ApplicationPattern + "|" + PressPattern + @") (?:ENG|FRE|TUR)";

    internal static bool IsHudocMetadataId(string id) => Regex.IsMatch(id, @"\A" + HudocIdentifierPattern + @"\z");

    internal static string HudocMetadataUrl(string id)
    {
        var space = id.IndexOf(' ');
        var press = id.StartsWith("003-",StringComparison.Ordinal);
        var field = press ? "doctype=PR AND itemid" : "appno";
        var query = "contentsitename:ECHR AND "+field+"=\"" + id[..space] + "\" AND languageisocode=\"" + id[(space+1)..] + "\"";
        var library = press ? "echrengpress" : "echreng";
        var rank = press ? "11111111-0000-0000-0000-000000000000" : "4180000c-8692-45ca-ad63-74bc4163871b";
        return HudocFeed + "?length=6&library="+library+"&query=" + Uri.EscapeDataString(query).Replace("%20", "+") +
            "&rankingModelId="+rank+"&sort=kpdate+Descending&start=0";
    }

    internal static bool HudocMetadataRequest(Uri uri)
    {
        if (uri.AbsolutePath != "/app/transform/rss" || uri.Query.Length > 450) return false;
        var match = Regex.Match(Uri.UnescapeDataString(uri.Query), @"(?:appno|itemid)=""(" + ApplicationPattern + "|" +
            PressPattern + @")""\+AND\+languageisocode=""(ENG|FRE|TUR)""");
        return match.Success && uri.AbsoluteUri == HudocMetadataUrl(match.Groups[1].Value + " " + match.Groups[2].Value);
    }

    public static OfficialPublicDocument[] Read(byte[] bytes, string id)
    {
        var application = id[..id.IndexOf(' ')];
        var language = id[(id.IndexOf(' ')+1)..];
        var press = application.StartsWith("003-",StringComparison.Ordinal);
        try
        {
            using var stream = new MemoryStream(bytes);
            using var reader = XmlReader.Create(stream,new XmlReaderSettings { DtdProcessing=DtdProcessing.Prohibit,
                XmlResolver=null,MaxCharactersInDocument=262144 });
            var root = XDocument.Load(reader).Root;
            if (root?.Name != "rss") throw Unrecognized();
            var channel = root.Elements("channel").Single();
            if (channel.Element("title")?.Value != "ECHR HUDOC Search Feed") throw Unrecognized();
            var items = channel.Elements("item").ToArray();
            if (items.Length > 6) throw Unrecognized();
            var documents = new List<OfficialPublicDocument>();
            foreach (var item in items)
            {
                string Field(string name) => item.Elements(name).Single().Value;
                var description = Field("description").Split(" - ",2,StringSplitOptions.None);
                if (!press&&(description.Length != 2 ||
                    !description[0].Split(';',StringSplitOptions.TrimEntries).Contains(application,StringComparer.Ordinal)))
                    throw Unrecognized();
                var kind = press ? "hudoc-press-release" : description[1] switch
                {
                    "Grand Chamber Judgment" or "Chamber Judgment" or "Committee Judgment" => "hudoc-judgment",
                    "Grand Chamber Decision" or "Chamber Decision" or "Committee Decision" or "Decision" => "hudoc-decision",
                    "Legal Summary" => "hudoc-summary",
                    "Press Release" => "hudoc-press-release",
                    "Communicated Case" => "hudoc-communicated",
                    _ => null
                };
                if (kind is null) continue;
                var link = Field("link");
                if ((press ? link!="https://hudoc.echr.coe.int/eng-press?i="+application :
                    !Regex.IsMatch(link,@"\Ahttps://hudoc\.echr\.coe\.int/eng\?i=00[123]-[0-9]{1,9}(?:-[0-9]{1,9})?\z")) ||
                    !DateTimeOffset.TryParseExact(Field("pubDate"),"r",CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal,out var date)) throw Unrecognized();
                if (kind == "hudoc-judgment" && !link.Contains("?i=001-",StringComparison.Ordinal)) throw Unrecognized();
                var title = SafeCourtTitle(Field("title"));
                var coverage = language == "TUR" ? "hudoc-unofficial-translation-metadata" : "hudoc-official-language-metadata";
                documents.Add(new(title,kind,application,date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
                    language,coverage,"",link));
            }
            return CourtMetadataResults(documents.DistinctBy(row=>row.SourceUrl).ToArray());
        }
        catch (Exception e) when (e is XmlException or InvalidOperationException)
        {
            throw Unrecognized();
        }
    }
}
