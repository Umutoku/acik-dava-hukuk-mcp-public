using System.Text.Json;
using AcikDava.HukukMcp;

internal static class CitationChecks
{
    internal static void Run()
    {
        const string hash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        var law = new CitationClaim("law", CitationRequest.Statute, "6100 madde 355");
        var other = new CitationClaim("other", CitationRequest.Statute, "6098 madde 344");
        var decision = new CitationClaim("decision", CitationRequest.Decision, "bedesten:1", "Yargıtay 6. Hukuk Dairesi",
            "2014/10412", "2015/7871", "2015-10-05");
        const string portalId = "yargitay-portal:3c4fb1d7-2efd-41e8-8484-e7fd09886e9c";
        var exactPortal = JsonSerializer.SerializeToElement(
            new { claims = new[] { new { key = "direct", kind = "decision", identifier = portalId,
                court = decision.Court, esasNo = decision.EsasNo, kararNo = decision.KararNo, date = decision.Date } } });
        if (CitationRequest.Parse(exactPortal).Claims.Single().Identifier != portalId)
            throw new Exception("A readable and exact official court identity could not enter citation verification.");
        var eu = new CitationClaim("eu", CitationRequest.InfoCuria, "ECLI:EU:C:2020:559");
        var individual = decision with { Identifier = "aym-individual:9dce1bf4-f91e-4bf5-9d5a-2a898e063004", EsasNo = null };
        if (!CitationRequest.Valid(individual) || CitationRequest.Valid(individual with { EsasNo = decision.EsasNo }) ||
            CitationRequest.Valid(decision with { EsasNo = null }))
            throw new Exception("Only AYM individual applications accept a citation without a docket number.");
        var statute = new CitationEvidence(LegislativeSources.Law, "6100", "https://www.mevzuat.gov.tr/", "HMK", "", hash,
            "article", "TUR", "", Article: "madde 355", Body: "6098 sayılı Türk Borçlar Kanunu’nun 344 üncü maddesine göre.");
        var second = statute with
        {
            Identifier = "6098",
            Article = "madde 344",
            Body = "HMK'nın 355. maddesi geçerlidir."
        };
        var judgment = new CitationEvidence("yargitay", decision.Identifier, "https://mevzuat.adalet.gov.tr/ictihat/1",
            "Karar", decision.Date!, hash, "text", "TUR", "", decision.Court, decision.EsasNo, decision.KararNo,
            Body: "6100 sayılı Hukuk Muhakemeleri Kanunu'nun (6100 sayılı Kanun) 355. maddesine ilişkin karar.");
        var metadata = new CitationEvidence(CitationRequest.InfoCuria, "C-311/18", "https://eur-lex.europa.eu/", "Karar", "2020-07-16",
            hash, "cellar-english-metadata", "ENG", "", Ecli: eu.Identifier, HashScope: "metadata-response", TranslationStatus: "unverified");

        var checks = new[]
        {
            PublicCitationVerifier.Compare(law, statute),
            PublicCitationVerifier.Compare(other, second),
            PublicCitationVerifier.Compare(decision, judgment),
            PublicCitationVerifier.Compare(eu, metadata),
        };
        var graph = CitationGraph.Build(checks, [new("law", "eu"), new("decision", "law")]);
        if (graph.Links.Count(link => link.InCycle) != 2 ||
            !graph.Links.Any(link => link is { From: "decision", To: "law", Status: "verified", InCycle: false } && link.Passage!.Contains("355")) ||
            !graph.Links.Any(link => link is { To: "eu", Status: "unresolved", Code: "link-not-attested" }))
            throw new Exception("Citation graph lost evidence, inferred an absent edge, or misidentified a cycle.");

        var passage = PublicCitationVerifier.Compare(decision with { Passage = "355.   maddesine ilişkin" }, judgment);
        var conflict = PublicCitationVerifier.Compare(decision with { Sha256 = new string('0', 64) }, judgment,
            ("KararNo", "2015/1", judgment.KararNo));
        var metadataOnly = PublicCitationVerifier.Compare(eu with { Passage = "This judicial passage cannot be checked." }, metadata);
        var stale = PublicCitationVerifier.Compare(law, statute with { Stale = true });
        if (passage is not { Status: "verified", Passage: "355. maddesine ilişkin" } ||
            conflict.Status != "conflict" || !conflict.Fields.SequenceEqual(["kararNo", "sha256"]) ||
            metadataOnly.Status != "unresolved" || metadataOnly.Evidence?.TranslationStatus != "unverified" ||
            stale.Status != "unresolved" ||
            JsonSerializer.Serialize(passage).Contains(judgment.Body, StringComparison.Ordinal))
            throw new Exception("Citation status or excerpt contract is incorrect.");

        var differentArticle = CitationGraph.Build([checks[2], PublicCitationVerifier.Compare(law,
            statute with { Article = "madde 35" })], []);
        if (differentArticle.Links.Length != 0)
            throw new Exception("A shorter article number was confused with the cited article.");

        var reference = decision with { Key = "prior", Identifier = "bedesten:2" };
        var prior = judgment with { Identifier = reference.Identifier, Body = "" };
        var newer = judgment with
        {
            Body = "Dairece verilen 05.10.2015 tarihli ve 2014/10412 E., 2015/7871 K. sayılı ilamla hüküm bozmuştur."
        };
        var graphRequest = new CitationLink("decision", "prior");
        if (SameChamber(newer, prior) is not { Status: "verified", Passage: { Length: > 0 } } ||
            SameChamber(newer, prior with { Date = "2015-10-06" }).Status != "unresolved" ||
            SameChamber(newer, prior with { Court = "7. Hukuk Dairesi" }).Status != "unresolved" ||
            SameChamber(newer with { Body = newer.Body!.Replace("Dairece", "Mahkemece") }, prior).Status != "unresolved")
            throw new Exception("Same-chamber links did not require the original court-relative wording and exact citations.");

        Console.WriteLine("Citation OK · exact evidence · disputed metadata/hash · bounded passage · absent links · cycles · translation status");

        CitationEdge SameChamber(CitationEvidence from, CitationEvidence to) =>
            CitationGraph.Build([PublicCitationVerifier.Compare(decision, from), PublicCitationVerifier.Compare(reference, to)],
                [graphRequest]).Links.Single();
    }
}
