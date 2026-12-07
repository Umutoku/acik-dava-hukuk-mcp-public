using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static partial class BoardDecisionRoutes
{
    internal const string Hsk = "hsk";
    internal const string Ethics = "public-ethics";
    internal const string Rtuk = "rtuk";
    internal const string HskEthics = "judicial-ethics";
    internal const string HskDiscipline = "judicial-discipline";
    internal const string EthicsViolation = "public-ethics-violation";
    internal const string EthicsPrinciple = "public-ethics-principle";
    internal const string RtukDecision = "broadcast-board-decision";
    internal const string RtukPrinciple = "broadcast-principle-decision";

    internal const string HskEthicsIndex = "https://" + OfficialBudgetHosts.Hsk + "/yargi-etigi-kararlari";
    internal const string HskDisciplineIndex = "https://" + OfficialBudgetHosts.Hsk + "/disiplin-kararlari_4242";
    internal const string EthicsViolationIndex = "https://" + OfficialBudgetHosts.Ethics + "/kararlar/etik-ihlal-kararlari/";
    internal const string EthicsPrincipleIndex = "https://" + OfficialBudgetHosts.Ethics + "/kararlar/ilke-kararlari/";
    internal const string RtukDecisionIndex = "https://" + OfficialBudgetHosts.Rtuk + "/ust-kurul-kararlari";
    internal const string RtukPrincipleIndex = "https://" + OfficialBudgetHosts.Rtuk + "/ust-kurul-ilke-kararlari-36";
    internal const string HskDisciplineAttachmentPrefix = "/Eklentiler/Dosyalar/";
    internal const string EthicsAttachmentPrefix = "/media/";
    internal const string RtukDecisionPrefix = "/UstKurulKarar/Detay/";
    internal const string HskEthicsAttachmentLegacy = "/Eklentiler/files/HSK GENEL KURULU- ETİK SON HALİ.pdf";
    internal const string HskEthicsAttachmentAdvice = "/Eklentiler/120120221431etik-istisare-kararipdf.pdf";
    internal const string HskEthicsAttachmentViolation = "/Eklentiler/220420261452ihlal-tespit-karari-13940549590-pdf.pdf";

    internal static Uri Index(string series, int page) => new(series switch
    {
        HskEthics => HskEthicsIndex,
        HskDiscipline => HskDisciplineIndex,
        EthicsViolation => EthicsViolationIndex,
        EthicsPrinciple => EthicsPrincipleIndex,
        RtukDecision => page == 1 ? RtukDecisionIndex : RtukDecisionIndex +
            "?" + BoardBroadcastDecisionIndex.PortalPageParameter + "=" + page.ToString(CultureInfo.InvariantCulture),
        RtukPrinciple => RtukPrincipleIndex,
        _ => throw new ArgumentOutOfRangeException(nameof(series))
    });

    internal static Uri? Attachment(Uri index, IElement anchor, string series)
    {
        if (anchor.GetAttribute("href") is not { Length: > 0 and <= 650 } href ||
            !Uri.TryCreate(index, href, out var address) || address.IdnHost != index.IdnHost ||
            address.Scheme != Uri.UriSchemeHttps || !address.IsDefaultPort || address.UserInfo.Length != 0 ||
            address.Query.Length != 0 || address.Fragment.Length != 0)
            return null;

        var path = Uri.UnescapeDataString(address.AbsolutePath);
        if (path.Contains('\\') || path.Any(char.IsControl))
            return null;
        var allowed = series switch
        {
            HskEthics => path is HskEthicsAttachmentLegacy or HskEthicsAttachmentAdvice or HskEthicsAttachmentViolation,
            HskDiscipline => path.StartsWith(HskDisciplineAttachmentPrefix, StringComparison.Ordinal) &&
                path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
                Guid.TryParseExact(path[HskDisciplineAttachmentPrefix.Length..^4], "D", out _),
            EthicsViolation or EthicsPrinciple => path.StartsWith(EthicsAttachmentPrefix, StringComparison.Ordinal) &&
                EthicsPdfPath().IsMatch(path.AsSpan(EthicsAttachmentPrefix.Length)),
            RtukDecision => path.StartsWith(RtukDecisionPrefix, StringComparison.OrdinalIgnoreCase) &&
                PositiveNumber().IsMatch(path.AsSpan(RtukDecisionPrefix.Length)),
            RtukPrinciple => RtukArticlePath().IsMatch(path),
            _ => false
        };
        return allowed ? address : null;
    }

    [GeneratedRegex(@"\A[a-zA-Z0-9]{6,16}/[\p{L}\p{M}\p{N} ._()\-]{1,200}\.pdf\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex EthicsPdfPath();

    [GeneratedRegex(@"\A[1-9][0-9]{0,9}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PositiveNumber();

    [GeneratedRegex(@"\A/[a-z0-9]+(?:-{1,3}[a-z0-9]+){2,24}/[1-9][0-9]{0,7}\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex RtukArticlePath();
}
