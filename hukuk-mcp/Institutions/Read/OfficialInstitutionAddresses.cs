using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class OfficialInstitutionAddresses
{
    public static string OfficialPublicUrl(string source, string? id)
    {
        if (id is null || id.Length > (source == ProcurementSources.DecisionCopy ? ProcurementSources.DecisionCopyIdLength : 60))
            throw new ArgumentException("Resmî belge kimliği gerekli.");

        return source switch
        {
            ProcurementSources.DecisionCopy when IsDecisionCopyId(id) => ProcurementSources.DecisionCopyUrl + id.ToLowerInvariant(),
            "hudoc" when Regex.IsMatch(id, @"\A001-[0-9]{1,9}\z") =>
                "https://hudoc.echr.coe.int/app/conversion/pdf/?filename=001-&id=" + id + "&library=ECHR",
            "kvkk" when Regex.IsMatch(id, @"\A[0-9]{1,9}/[0-9]{4}-[0-9]{1,9}\z") =>
                "https://www.kvkk.gov.tr/Icerik/" + id,
            "competition" when Guid.TryParseExact(id, "D", out var guid) && id.Length == 36 =>
                "https://www.rekabet.gov.tr/Karar?kararId=" + guid.ToString("D"),
            "dergipark" when PublicBibliographicIdentifiers.IsArticleNumber(id) =>
                "https://dergipark.org.tr/api/public/oai/?verb=GetRecord&metadataPrefix=oai_dc&identifier=oai%3Adergipark.org.tr%3Aarticle%2F"+id,
            "eurlex" when EurLexClient.IsEurLexId(id) => EurLexClient.EurLexUrl(id),
            "hudoc-metadata" when HudocMetadataClient.IsHudocMetadataId(id) => HudocMetadataClient.HudocMetadataUrl(id),
            "infocuria" when InfoCuriaClient.IsInfoCuriaId(id) => InfoCuriaClient.InfoCuriaUrl(id),
            "tbmm" when PublicationRecords.TbmmUrl(id) is { } tbmm => tbmm,
            "tcmb-rates" when PublicationRecords.TcmbUrl(id) is { } rates => rates,
            _ => throw new ArgumentException("Kaynak veya belge kimliği desteklenmiyor.")
        };
    }

    public static bool OfficialPublicRequest(Uri uri)
    {
        var url = uri.AbsoluteUri;
        return uri.IdnHost switch
        {
            ProcurementSources.ArchiveHost => url.StartsWith(ProcurementSources.DecisionCopyUrl, StringComparison.Ordinal) &&
                IsDecisionCopyId(url.AsSpan(ProcurementSources.DecisionCopyUrl.Length)),
            "hudoc.echr.coe.int" => HudocMetadataClient.HudocMetadataRequest(uri) || Regex.IsMatch(url, @"\Ahttps://hudoc\.echr\.coe\.int/app/conversion/pdf/\?filename=001-&id=001-[0-9]{1,9}&library=ECHR\z"),
            "www.kvkk.gov.tr" => Regex.IsMatch(url, @"\Ahttps://www\.kvkk\.gov\.tr/Icerik/[0-9]{1,9}/[0-9]{4}-[0-9]{1,9}\z"),
            "www.rekabet.gov.tr" => Regex.IsMatch(url, @"\Ahttps://www\.rekabet\.gov\.tr/Karar\?kararId=[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}\z"),
            "dergipark.org.tr" => Regex.IsMatch(url,@"\Ahttps://dergipark\.org\.tr/api/public/oai/\?verb=GetRecord&metadataPrefix=oai_dc&identifier=oai%3Adergipark\.org\.tr%3Aarticle%2F[1-9][0-9]{0,9}\z"),
            "publications.europa.eu" => EurLexClient.EurLexRequest(uri) || InfoCuriaClient.InfoCuriaRequest(uri),
            "www.tbmm.gov.tr" => Regex.IsMatch(url, @"\Ahttps://www\.tbmm\.gov\.tr/Yasama/Kanun/[a-f0-9]{8}-(?:[a-f0-9]{4}-){3}[a-f0-9]{12}\z"),
            "www.tcmb.gov.tr" => Regex.IsMatch(url, @"\Ahttps://www\.tcmb\.gov\.tr/kurlar/[0-9]{6}/[0-9]{8}\.xml\z"),
            _ => false
        };
    }

    private static bool IsDecisionCopyId(ReadOnlySpan<char> value)
    {
        if (value.Length != ProcurementSources.DecisionCopyIdLength)
            return false;
        foreach (var character in value)
        {
            if (!char.IsAsciiHexDigit(character))
                return false;
        }
        return true;
    }
}
