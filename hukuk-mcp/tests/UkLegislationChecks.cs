using System.Text;
using AcikDava.HukukMcp;

internal static class UkLegislationChecks
{
    private const string Source = UkLegislationSearchClient.Source;
    private const string Identity = "ukpga/2018/12/section/3";
    private const string DatedQuery = Identity + " | 2024-01-01";
    private const string OriginalQuery = Identity + " | original";
    private const string Origin = "http://www.legislation.gov.uk";
    private const string ExactActPath = "/ukpga/2018/12";
    private const string ExactSectionPath = "/" + Identity;

    internal static void Run()
    {
        var original = UkLegislationSection.Parse(OriginalQuery);
        var historical = UkLegislationSection.Parse(DatedQuery);
        var now = DateTimeOffset.Parse("2026-11-30T00:00:00Z");
        var (enacted, originalNote) = UkLegislationXml.Read(original, Fixture("enacted", "Originally enacted wording."), now);
        var (dated, historicalNote) = UkLegislationXml.Read(historical, Fixture("2024-01-01", "Dated wording."), now);
        Check(originalNote is null && historicalNote is null && enacted.Id != dated.Id, "Edition IDs");
        Check(enacted.Url == "https://www.legislation.gov.uk/ukpga/2018/12/section/3/enacted" &&
            enacted.DecisionDate == "2018-05-23" && enacted.Details?["edition"] == "as-enacted", "Original identity");
        Check(dated.Url == "https://www.legislation.gov.uk/ukpga/2018/12/section/3/2024-01-01" &&
            dated.DecisionDate == "2024-01-01" && dated.Details?["pointInTime"] == "2024-01-01" &&
            dated.Details["enactmentDate"] == "2018-05-23" && dated.Details["edition"] == "point-in-time", "Dated identity");
        Check(enacted.Text.Contains("Originally enacted wording.", StringComparison.Ordinal) &&
            dated.Text.Contains("Dated wording.", StringComparison.Ordinal) &&
            !dated.Text.Contains("Excluded by date.", StringComparison.Ordinal) &&
            dated.Sha256.Length == 64 && dated.Sha256 != enacted.Sha256, "Different text and digest");
        Check(!enacted.Text.Contains("Outside the exact section.", StringComparison.Ordinal), "No neighboring text");
        Check(UkLegislationSection.Parse("ukpga/1992/12/section/1a | 2024-01-04").Identity ==
            "ukpga/1992/12/section/1A", "Alphabetic section suffix");

        Throws(() => UkLegislationSearchClient.Validate(Source, OriginalQuery, 2, new()), "unsupported-filter");
        Throws(() => UkLegislationSearchClient.Validate(Source, OriginalQuery, 1, new(From: "2024-01-01")), "unsupported-filter");
        Throws(() => UkLegislationSection.Parse("https://example.org/" + OriginalQuery), "invalid-query");
        Throws(() => UkLegislationSection.Parse(Identity + " | 1989-04-01"), "invalid-query");
        Throws(() => UkLegislationSection.Parse(Identity + " | 2024-02-30"), "invalid-query");
        Throws(() => UkLegislationXml.Read(historical, Fixture("enacted", "Wrong edition."), now), "source-changed");
        Throws(() => UkLegislationXml.Read(historical, Fixture("2024-01-01", "Wrong valid date.", valid: "2024-01-02"), now), "source-changed");
        Throws(() => UkLegislationXml.Read(original, Fixture("enacted", "Wrong section.", sectionNumber: "4"), now), "source-changed");
        Throws(() => UkLegislationXml.Read(original, Fixture("enacted", "Wrong chapter.", actNumber: "13"), now), "source-changed");
        Throws(() => UkLegislationXml.Read(original, Fixture("enacted", "Untrusted origin.", origin: "https://example.org"), now), "source-changed");
        Throws(() => UkLegislationXml.Read(original, Encoding.UTF8.GetBytes("<!DOCTYPE invalid []><invalid/>"), now), "source-changed");

        var (outOfDate, outOfDateNote) = UkLegislationXml.Read(historical,
            Fixture("2024-01-01", "Not applicable.", provisionAttributes: "Match=\"false\" Status=\"Prospective\""), now);
        Check(outOfDate.Text.Length == 0 && outOfDateNote is not null &&
            outOfDate.Details?["publisherDateMatch"] == "false", "Nonmatching provision");
        var (extent, extentNote) = UkLegislationXml.Read(historical,
            Fixture("2024-01-01", "Extent-limited.", provisionAttributes: "AltVersionRefs=\"v1\""), now);
        Check(extentNote is not null && extent.Details?["concurrentExtentVersions"] == "true", "Parallel extent disclosure");
        var (bounded, _) = UkLegislationXml.Read(original, Fixture("enacted", new string('x', 24_001)), now);
        Check(bounded.Text.Length == 24_000 && bounded.Details?["textScope"] == "bounded-excerpt", "Bounded section text");
        Console.WriteLine("UK legislation OK · exact Act and section · original vs point-in-time · text and hashes · date and extent limits");
    }

    private static byte[] Fixture(string edition, string text, string? valid = null, string sectionNumber = "3",
        string actNumber = "12", string origin = Origin, string provisionAttributes = "")
    {
        var validDate = edition == "enacted" ? "" : $"<dct:valid>{valid ?? edition}</dct:valid>";
        var status = edition == "enacted" ? "final" : "revised";
        return Encoding.UTF8.GetBytes($"""
            <Legislation xmlns="http://www.legislation.gov.uk/namespaces/legislation"
              xmlns:ukm="http://www.legislation.gov.uk/namespaces/metadata"
              xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:dct="http://purl.org/dc/terms/"
              DocumentURI="{origin}{ExactActPath}/{edition}">
              <ukm:Metadata>
                <dc:identifier>{origin}{ExactSectionPath}/{edition}</dc:identifier>
                <dc:title>Sample Act</dc:title>{validDate}
                <ukm:PrimaryMetadata>
                  <ukm:DocumentClassification>
                    <ukm:DocumentMainType Value="UnitedKingdomPublicGeneralAct"/>
                    <ukm:DocumentStatus Value="{status}"/>
                  </ukm:DocumentClassification>
                  <ukm:Year Value="2018"/><ukm:Number Value="{actNumber}"/><ukm:EnactmentDate Date="2018-05-23"/>
                </ukm:PrimaryMetadata>
              </ukm:Metadata>
              <Primary><Body><P1group>
                <P1 DocumentURI="{origin}{ExactSectionPath}/{edition}" IdURI="{origin}/id{ExactSectionPath}" {provisionAttributes}>
                  <Pnumber>{sectionNumber}</Pnumber><P1para><Text>{text}</Text>
                    <P2 Match="false"><Pnumber>1</Pnumber><P2para><Text>Excluded by date.</Text></P2para></P2>
                  </P1para>
                </P1>
                <P1><Pnumber>4</Pnumber><P1para><Text>Outside the exact section.</Text></P1para></P1>
              </P1group></Body></Primary>
            </Legislation>
            """);
    }

    private static void Throws(Action action, string code)
    {
        try
        {
            action();
        }
        catch (ResearchFailure failure) when (failure.Code == code)
        {
            return;
        }
        throw new InvalidOperationException($"UK legislation expected failure {code}.");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException($"UK legislation assertion failed: {label}");
    }
}
