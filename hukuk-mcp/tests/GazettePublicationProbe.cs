using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AcikDava.HukukMcp;

internal static class GazettePublicationProbe
{
    private const RegexOptions Options = RegexOptions.Singleline | RegexOptions.CultureInvariant;
    private const string AmendmentText = "cevap süresinin bitiminden itibaren işlemeye başlamak";

    internal static async Task Run(string stateDirectory, string scenario)
    {
        var (address, publication, issue, article) = scenario switch
        {
            "tbk" => ("https://www.resmigazete.gov.tr/eskiler/2011/02/20110204-1.htm", "4 Şubat 2011", 27836, 49),
            "hmk" => ("https://www.resmigazete.gov.tr/eskiler/2011/02/20110204-2.htm", "4 Şubat 2011", 27836, 127),
            "hmk-amendment" => ("https://resmigazete.gov.tr/eskiler/2020/07/20200728-14.htm", "28 Temmuz 2020", 31199, 12),
            _ => throw new ArgumentException(nameof(scenario))
        };
        var state = Path.GetFullPath(stateDirectory);
        using var http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(8)
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        var clock = TimeProvider.System;
        var transport = new OfficialTransport(http, new RequestBudget(state, clock), clock, new(state));
        try
        {
            var body = await transport.Fetch(request, 4 * 1024 * 1024, "text/html", CancellationToken.None);
            var decoded = Regex.Replace(Decode(body), @"\s+", " ", Options, TimeSpan.FromMilliseconds(150));
            var heading = $@"{Regex.Escape(publication)}.{{0,250}}Sayı\s*:\s*{issue}\b";
            var articleRange = $@"\bMADDE\s+{article}\s*[-–—]\s*(?<text>.*?)\bMADDE\s+{article + 1}\s*[-–—]";
            var passage = Regex.Match(decoded, articleRange, Options, TimeSpan.FromMilliseconds(150)).Groups["text"].Value;
            var verified = Regex.IsMatch(decoded, heading, Options, TimeSpan.FromMilliseconds(150)) && (scenario switch
            {
                "tbk" => passage.Contains("Kusurlu ve hukuka aykırı bir fiille", StringComparison.Ordinal) &&
                    passage.Contains("ahlaka aykırı bir fiille", StringComparison.Ordinal),
                "hmk" => passage.Contains("Cevap dilekçesini verme süresi", StringComparison.Ordinal) &&
                    !passage.Contains(AmendmentText, StringComparison.Ordinal),
                _ => passage.Contains("127 nci maddesinin birinci fıkrasına", StringComparison.Ordinal) &&
                    passage.Contains(AmendmentText, StringComparison.Ordinal)
            });
            Console.WriteLine(JsonSerializer.Serialize(new { url = address, issue, article, publication, verified }));
            if (!verified)
                Environment.ExitCode = 1;
        }
        catch (ResearchFailure failure)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { url = address, failure.Code, failure.RetryAt }));
            Environment.ExitCode = 1;
        }
    }

    private static string Decode(byte[] bytes)
    {
        try
        {
            return DocumentText.Html(bytes, CancellationToken.None).Normalize();
        }
        catch (DecoderFallbackException)
        {
            const int TurkishWindows = 1254;
            var encoding = CodePagesEncodingProvider.Instance.GetEncoding(TurkishWindows)!;
            return DocumentText.Html(Encoding.UTF8.GetBytes(encoding.GetString(bytes)), CancellationToken.None).Normalize();
        }
    }
}
