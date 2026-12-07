using System.Globalization;

namespace AcikDava.HukukMcp;

internal static class BulletinSources
{
    internal const string Spk = "spk";
    internal const string Advertising = "advertising-board";
    internal const string Insurance = "insurance";
    internal const string Newsletter = "e-bulten";
    internal const string Journal = "hakem-karar-dergisi";
    internal const string SpkHost = "spk.gov.tr";
    internal const string CommerceHost = "ticaret.gov.tr";
    internal const string CommerceAlias = "www." + CommerceHost;
    internal const string InsuranceHost = "www.sigortatahkim.org";
    internal const string SpkRoot = "https://" + SpkHost + "/spk-bultenleri/";
    internal const string AdvertisingPath = "https://" + CommerceAlias + "/tuketici/ticari-reklamlar/reklam-kurulu-kararlari";
    internal const string InsuranceRoot = "https://" + InsuranceHost + "/sayfa/";
    internal const string Pdf = "application/pdf";
    internal const string Html = "text/html";

    internal static bool Supports(string source) => source is Spk or Advertising or Insurance;

    internal static Uri Directory(SearchRequest input) => new(input.Source switch
    {
        Spk => SpkRoot + input.Query[..4] + "-yili-spk-bultenleri" +
            (input.Page == 1 ? "" : "?s=" + input.Page.ToString(CultureInfo.InvariantCulture)),
        Advertising => AdvertisingPath,
        _ => InsuranceRoot + (input.Filters.BulletinSeries == Journal ? Journal : "bultenler")
    });
}
