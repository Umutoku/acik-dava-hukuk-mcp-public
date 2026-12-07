using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal enum TradeRemedyPhase { Investigation, Completed, Measure }

internal sealed record TradeRemedyCase(string Number, string Title, string Product, string Countries,
    string Instrument, Uri Address, TradeRemedyNotice? Notice = null, string? Docket = null,
    string? TariffCode = null, DateOnly? ListedDay = null, string? ListedIssue = null, string? MeasureType = null);

internal sealed record TradeRemedyNotice(string Kind, string Number, Uri Address, DateOnly Date, string? ListedIssue);

internal sealed record TradeRemedyDirectoryPage(IReadOnlyList<TradeRemedyCase> Cases, bool HasMore);

internal static partial class TradeRemedyDirectory
{
    internal const string MinistryRoot = "https://" + BulletinSources.CommerceAlias;
    private const string CommonPath = "/ithalat/ticaret-politikasi-savunma-araclari/";
    internal const string AntiRoot = CommonPath + "damping-ve-subvansiyon/";
    internal const string SafeguardRoot = CommonPath + "korunma-onlemleri/";
    internal const string Investigations = "sorusturmalar";
    internal const string Measures = "yururlukteki-onlemler";
    internal const string Completed = "/tamamlanan-sorusturmalar-completed-investigations";
    internal const string Ongoing = "/devam-eden-sorusturmalar-ongoing-investigations";
    internal const string Html = "text/html";
    internal const string Pdf = "application/pdf";

    internal static Uri Index(bool safeguard, TradeRemedyPhase phase, int page)
    {
        var path = (safeguard, phase) switch
        {
            (true, TradeRemedyPhase.Measure) => SafeguardRoot + Measures,
            (true, TradeRemedyPhase.Completed) => SafeguardRoot + Investigations + Completed,
            (true, _) => SafeguardRoot + Investigations + Ongoing,
            (false, TradeRemedyPhase.Completed) => AntiRoot + Investigations + Completed,
            _ => AntiRoot + Investigations
        };
        var pageSuffix = page > 1 ? "?s=" + page.ToString(CultureInfo.InvariantCulture) : "";
        return new(MinistryRoot + path + pageSuffix);
    }

    internal static TradeRemedyDirectoryPage Read(Uri index, byte[] payload, bool safeguard)
    {
        using var document = RegulatorPublicationMarkup.Parse(payload);
        var zone = document.QuerySelector(".__zone");
        var list = zone?.QuerySelector(".__content ul.dizin-content") ?? throw TradeRemedySearchClient.Changed();
        var heading = SearchText.FoldTurkish(Text(zone?.QuerySelector(".__header h2")));
        if (heading is not ("sorusturmalar" or "yururlukteki onlemler" or
            "devam eden sorusturmalar - ongoing investigations" or
            "tamamlanan sorusturmalar - completed investigations"))
            throw TradeRemedySearchClient.Changed();

        var cases = new List<TradeRemedyCase>();
        foreach (var anchor in list.QuerySelectorAll("li > a[href]"))
        {
            var address = Link(index, anchor);
            var title = Text(anchor.QuerySelector("h5"));
            if (address is null || !IsMinistryChild(index, address) || title.Length is < 4 or > 700)
                continue;
            if (ReadCase(title, address, safeguard) is { } row)
                cases.Add(row);
        }
        if (cases.Count == 0)
            throw TradeRemedySearchClient.Changed();
        return new(cases.DistinctBy(row => row.Address).ToArray(),
            zone?.QuerySelector("ul.pagination li[title='Next Page']:not(.disabled)") is not null);
    }

    internal static Uri ReadWorkbookAddress(Uri index, byte[] payload, TradeRemedyPhase phase)
    {
        using var document = RegulatorPublicationMarkup.Parse(payload);
        var selector = phase == TradeRemedyPhase.Measure ? ".__side-menu a[href]" : ".__content ul.dizin-content a[href]";
        var label = phase == TradeRemedyPhase.Measure ? "yururlukteki onlemler" : "devam eden sorusturmalarin listesi";
        var addresses = document.QuerySelectorAll(selector)
            .Where(anchor => SearchText.FoldTurkish(Text(anchor.QuerySelector("h5") ?? anchor))
                .StartsWith(label, StringComparison.Ordinal))
            .Select(anchor => Link(index, anchor)).OfType<Uri>()
            .Where(address => address.IdnHost is BulletinSources.CommerceHost or BulletinSources.CommerceAlias &&
                WorkbookPath().IsMatch(Uri.UnescapeDataString(address.AbsolutePath))).Distinct().ToArray();
        return addresses is [var exact] ? exact : throw TradeRemedySearchClient.Changed();
    }

    internal static TradeRemedyNotice[] ReadNotices(TradeRemedyCase selected, byte[] payload)
    {
        using var document = RegulatorPublicationMarkup.Parse(payload);
        var zone = document.QuerySelector(".__zone");
        if (SearchText.FoldTurkish(Text(zone?.QuerySelector(".__header h2"))) != SearchText.FoldTurkish(selected.Title))
            throw TradeRemedySearchClient.Unverified();
        var content = zone?.QuerySelector("div.__content") ?? throw TradeRemedySearchClient.Changed();
        return content.QuerySelectorAll("a[href]").Select(anchor => ReadNotice(selected.Address, anchor))
            .OfType<TradeRemedyNotice>().DistinctBy(notice => notice.Address).Take(12).ToArray();
    }

    internal static TradeRemedyCase? ReadCase(string title, Uri address, bool safeguard)
    {
        var number = NoticeNumber().Match(title);
        if (!number.Success)
            return null;
        var tail = title[(number.Index + number.Length)..].Trim(' ', '-', '–', '—');
        var split = ProductSeparator(tail);
        if (split < 0)
            return null;
        var countries = EnglishTail().Replace(tail[(split + 1)..], "").Trim();
        var product = tail[..split].Trim();
        if (product.Length is < 2 or > 220 || countries.Length is < 2 or > 420)
            return null;
        var prefix = SearchText.FoldTurkish(title[..number.Index]);
        var instrument = safeguard ? "safeguard" : prefix.StartsWith("ds", StringComparison.Ordinal) ? "anti-dumping" :
            prefix.StartsWith("ss", StringComparison.Ordinal) || prefix.StartsWith("subvansiyon", StringComparison.Ordinal)
                ? "countervailing" : "trade-remedy";
        return new(number.Value, title, product, countries, instrument, address);
    }

    internal static TradeRemedyNotice? GazetteNotice(string label, Uri address)
    {
        if (address.IdnHost is not (LegislativeSources.GazetteHost or LegislativeSources.GazetteAlias))
            return null;
        var path = GazettePath().Match(address.AbsolutePath);
        if (!path.Success || !DateOnly.TryParseExact(path.Groups["day"].Value, "yyyyMMdd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ||
            path.Groups["year"].Value != date.ToString("yyyy", CultureInfo.InvariantCulture) ||
            path.Groups["month"].Value != date.ToString("MM", CultureInfo.InvariantCulture))
            return null;
        var folded = SearchText.FoldTurkish(label);
        var kind = folded.Contains("acilis", StringComparison.Ordinal) ? "opening-notice" :
            folded.Contains("kapanis", StringComparison.Ordinal) ? "closing-notice" :
            folded.Contains("gecici", StringComparison.Ordinal) ? "interim-measure" :
            folded.Contains("karar", StringComparison.Ordinal) ? "measure-decision" : "gazette-notice";
        var number = NoticeNumber().Match(label);
        if (!number.Success)
            number = DecisionNumber().Match(label);
        if (!number.Success)
            return null;
        var identity = number.Groups["decision"].Success ? number.Groups["decision"].Value : number.Value;
        var issue = ListedGazette().Match(folded);
        if (issue.Success && (!RegulatorPublicationMarkup.TryDay(issue.Groups["date"].Value, out var listed) || date != listed))
            return null;
        return new(kind, identity, address, date, issue.Success ? issue.Groups["issue"].Value : null);
    }

    private static TradeRemedyNotice? ReadNotice(Uri origin, IElement anchor) =>
        Link(origin, anchor) is { } address ? GazetteNotice(Text(anchor), address) : null;

    private static Uri? Link(Uri origin, IElement anchor)
    {
        var href = anchor.GetAttribute("href");
        return !string.IsNullOrEmpty(href) && href.Length < 750 && Uri.TryCreate(origin, href, out var uri) &&
            uri is { Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0, Query.Length: 0, Fragment.Length: 0 } &&
            !Uri.UnescapeDataString(uri.AbsolutePath).Any(ch => char.IsControl(ch) || ch == '\\') ? uri : null;
    }

    private static bool IsMinistryChild(Uri parent, Uri child)
    {
        var prefix = parent.AbsolutePath + "/";
        return child.IdnHost is BulletinSources.CommerceHost or BulletinSources.CommerceAlias &&
            child.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal) &&
            Slug().IsMatch(child.AbsolutePath[prefix.Length..]);
    }

    private static string Text(IElement? element) => RegulatorPublicationMarkup.Compact(element?.TextContent ?? "");

    private static int ProductSeparator(string title)
    {
        var depth = 0;
        var fallback = -1;
        for (var offset = 0; offset < title.Length; offset++)
        {
            switch (title[offset])
            {
                case '(': depth++; break;
                case ')': depth = Math.Max(0, depth - 1); break;
                case '–' or '—' when depth == 0: return offset;
                case '-' when depth == 0:
                    if (offset > 0 && offset < title.Length - 1 && char.IsWhiteSpace(title[offset - 1]) &&
                        char.IsWhiteSpace(title[offset + 1]))
                        return offset;
                    fallback = fallback < 0 ? offset : fallback;
                    break;
            }
        }
        return fallback;
    }

    [GeneratedRegex(@"\b[12][0-9]{3}/[1-9][0-9]{0,4}\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    internal static partial Regex NoticeNumber();
    [GeneratedRegex(@"(?:Sayısı|No)\s*:\s*(?<decision>[1-9][0-9]{0,5})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex DecisionNumber();
    [GeneratedRegex(@"\A/eskiler/(?<year>[12][0-9]{3})/(?<month>[0-9]{2})/(?<day>[12][0-9]{7})(?:M[1-9]?)?-[1-9][0-9]{0,2}\.(?:htm|pdf)\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex GazettePath();
    [GeneratedRegex(@"\brg\s*:\s*(?<date>[0-9.]{8,10})\s*[-–—]\s*(?<issue>[0-9]{4,6})\b", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ListedGazette();
    [GeneratedRegex(@"\A[a-z0-9-]{1,320}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Slug();
    [GeneratedRegex(@"\A/data/[a-f0-9]{24}/[^/]{1,170}\.xlsx\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex WorkbookPath();
    [GeneratedRegex(@"\s+\([^()]{4,400}\)\s*\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex EnglishTail();
}
