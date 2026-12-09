using AcikDava.HukukMcp;

internal static class CaseResearchEvidenceChecks
{
    internal static void Run()
    {
        const string oldExcerpt = "Bu sentetik olayda ileri sürülen talep esastan reddedilmiştir.";
        const string newExcerpt = "Bu sentetik olayda ileri sürülen talep esastan kabul edilmiştir.";
        var older = new CitationClaim("older", CitationRequest.Decision, "bedesten:93001", "3. Hukuk Dairesi",
            "2030/101", "2030/201", "2030-12-08", Passage: oldExcerpt);
        var newer = new CitationClaim("newer", CitationRequest.Decision, "bedesten:93002", "3. Hukuk Dairesi",
            "2040/102", "2040/202", "2040-12-08", Passage: newExcerpt);
        var oldRecord = Evidence(older, oldExcerpt);
        var newRecord = Evidence(newer, newExcerpt);

        var checkedOld = PublicCitationVerifier.Compare(older, oldRecord);
        var checkedNew = PublicCitationVerifier.Compare(newer, newRecord);
        if (checkedOld is not { Status: "verified", Passage.Length: > 0 } ||
            checkedNew is not { Status: "verified", Passage.Length: > 0 })
            throw new InvalidOperationException("Her karardaki açık ve ayrı pasajın kaynak metninde doğrulanması gerekir.");

        var graph = CitationGraph.Build([checkedOld, checkedNew], [new("older", "newer"), new("newer", "older")]);
        if (graph.Links.Length != 2 || graph.Links.Any(link => link.Status != "unresolved" || link.Passage is not null))
            throw new InvalidOperationException("Tarih ve farklı sonuç kendi başına içtihat atfı üretmemeli.");

        var wrongOutcome = PublicCitationVerifier.Compare(older with { Passage = newExcerpt }, oldRecord);
        var metadataOnly = PublicCitationVerifier.Compare(older, oldRecord with { Coverage = "metadata", Body = "" });
        if (wrongOutcome.Status != "conflict" || !wrongOutcome.Fields.Contains("passage") ||
            metadataOnly.Status != "unresolved" || metadataOnly.Passage is not null)
            throw new InvalidOperationException("Ters sonuç veya yalnız künye, karşı yönde karar kanıtı sayılamaz.");

        var actualCitation = newRecord with
        {
            Body = newExcerpt + " 3. Hukuk Dairesi E. 2030/101 K. 2030/201 sayılı kararını değerlendirmiştir."
        };
        var edge = CitationGraph.Build([checkedOld, PublicCitationVerifier.Compare(newer, actualCitation)],
            [new("newer", "older")]).Links.Single();
        if (edge is not { Status: "verified", From: "newer", To: "older", Passage.Length: > 0 } ||
            edge.SourceUrl != newRecord.Url)
            throw new InvalidOperationException("Açık metin atfı yalnız bağlantı kurulduğu yön ve asıl pasajla gösterilmeli.");

        Console.WriteLine("Case evidence OK · exact passages · age does not prove an edge · conflicting passage rejected · metadata alone unresolved");
    }

    private static CitationEvidence Evidence(CitationClaim claim, string body) =>
        new("yargitay", claim.Identifier, "https://example.invalid/" + Uri.EscapeDataString(claim.Identifier), "Sentetik karar",
            claim.Date!, new string('a', 64), "text", "TUR", "", claim.Court, claim.EsasNo, claim.KararNo, Body: body);
}
