using System.Text;
using AcikDava.HukukMcp;

internal static class GovInfoConstitutionChecks
{
    private const string Package = "GPO-CONAN-2026-SUPP";
    private const string Address = "https://www.govinfo.gov/app/details/" + Package;
    private const string Sample = $"""
        <mods xmlns="http://www.loc.gov/mods/v3">
          <titleInfo><title>Constitution of the United States of America: Analysis and Interpretation - 2026 Supplement</title></titleInfo>
          <originInfo><dateIssued>2026-10-20</dateIssued><publisher>U.S. Government Publishing Office</publisher></originInfo>
          <identifier type="uri">{Address}</identifier><identifier type="preferred citation">S. Doc. 119-7</identifier>
          <recordInfo><recordIdentifier source="DGPO">{Package}</recordIdentifier></recordInfo>
          <extension><docClass>SDOC</docClass><accessId>{Package}</accessId></extension>
          <extension><collectionCode>GPO</collectionCode></extension>
          <location><url>https://www.govinfo.gov/content/pkg/{Package}/pdf/{Package}.pdf</url></location>
        </mods>
        """;

    internal static void Run()
    {
        var id = GovInfoConstitutionId.Parse("gpo-conan-2026-supp") ?? throw new InvalidOperationException("Missing CONAN identifier.");
        GovInfoPublicationSearchClient.Validate(GovInfoPublicationSearchClient.Source, Package, 1, new());
        if (id.Package != Package || !id.Supplement || GovInfoConstitutionId.Parse(Package + "/more") is not null ||
            GovInfoConstitutionId.Parse("GPO-CONAN-1991") is not null)
            throw new InvalidOperationException("GovInfo CONAN exact input boundary changed.");
        var result = Read(id, Sample);
        if (result is not { KararNo: Package, Url: Address, DecisionDate: "2026-10-20", Text: "", Sha256.Length: 64 } ||
            result.Details?["senateDocumentCitation"] != "S. Doc. 119-7" || result.Details?["editionType"] != "supplement")
            throw new InvalidOperationException("GovInfo CONAN body or evidence scope changed.");
        var wrong = Sample.Replace("<docClass>SDOC</docClass>", "<docClass>CRPT</docClass>", StringComparison.Ordinal);
        try { _ = Read(id, wrong); }
        catch (ResearchFailure error) when (error.Code == "source-changed")
        {
            Console.WriteLine("GovInfo CONAN OK · edition identity, Senate document citation, MODS hash and no body");
            return;
        }
        throw new InvalidOperationException("Wrong GovInfo publication class was accepted.");
    }

    private static SearchDocument Read(GovInfoConstitutionId id, string xml) =>
        GovInfoConstitutionMods.Read(id, Encoding.UTF8.GetBytes(xml), DateTimeOffset.UnixEpoch);
}
