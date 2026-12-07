using System.Text;
using AcikDava.HukukMcp;

internal static class TitckPublicationChecks
{
    internal static void Run()
    {
        var regulation = TitckPublicationCatalog.Publications[0];
        var claims = TitckPublicationCatalog.Publications[1];
        var classification = TitckPublicationCatalog.Publications[2];
        TitckPublicationSearchClient.Validate("titck", "yonetmelik:40405", 1, new());
        TitckPublicationSearchClient.Validate("titck", "kilavuz:KÜD-KLVZ-11", 1, new(From: "2024-10-08"));
        Expect("invalid-query", () => TitckPublicationSearchClient.Validate("titck", "kayit:40405", 1, new()));
        Expect("unsupported-filter", () => TitckPublicationSearchClient.Validate("titck", "40405", 2, new()));

        var index = $"""
            <main id=main_contents><div class="tab-pane active">
                <a href="{TitckPublicationCatalog.MbsRecord}">08.05.2023 ve 32184 Mükerrer Kozmetik Ürünler Yönetmeliği</a>
            </div></main>
            """;
        TitckPublicationEvidence.VerifyListing(regulation, Bytes(index));
        Expect("source-changed", () => TitckPublicationEvidence.VerifyListing(regulation, Bytes(index.Replace("32184", "32185"))));
        var gazette = """
            <p>8 Mayıs 2023 Pazartesi Resmî Gazete Sayı : 32184 (Mükerrer)</p>
            <p>Türkiye İlaç ve Tıbbî Cihaz Kurumundan: KOZMETİK ÜRÜNLER YÖNETMELİĞİ</p>
            <p>MADDE 39- (1) Bu Yönetmelik yayımı tarihinden altı ay sonra yürürlüğe girer.</p>
            """;
        var regulationEvidence = TitckPublicationEvidence.ReadRegulation(regulation, Bytes(gazette));
        if (regulationEvidence.Sha256.Length != 64 || regulation.PublishedOn == regulation.EffectiveOn)
            throw new Exception("Gazette publication and effectiveness should be distinct.");
        Expect("identity-unverified", () => TitckPublicationEvidence.ReadRegulation(regulation,
            Bytes(gazette.Replace("altı ay sonra", "bir gün sonra"))));

        var notice = $"""
            <main id=main_contents>
                <div id=v2DetailCard>
                    <div class=detail-meta><span class=meta-pill>14.10.2024</span></div>
                    <p class=v2-detail-body>08.10.2024 tarihli ve 20490 sayılı makam oluru ile duyurulmuştur.</p>
                </div>
                <div class=v2-doc-table-desktop><a class=doc-action-btn-download href="{claims.Document.AbsolutePath}"
                    title="Kozmetik Ürün İddialarına İlişkin Kılavuz">PDF</a></div>
            </main>
            """;
        TitckPublicationEvidence.VerifyListing(claims, Bytes(notice));
        Expect("source-changed", () => TitckPublicationEvidence.VerifyListing(claims,
            Bytes(notice.Replace($"href=\"{claims.Document.AbsolutePath}", $"href=\"https://example.com{claims.Document.AbsolutePath}"))));
        var claimsProof = TitckPublicationEvidence.VerifyGuidanceHeaders(claims, "synthetic",
            "iddialarina iliskin kilavuz kud-klvz11 -rev.06 6. revizyon yururluk tarihi 08.10.2024",
            "kud-klvz-11 07.04.2014 08.10.2024 6 2/16");
        if (claimsProof.RevisionConflict || claimsProof.Revision != 6)
            throw new Exception("Consistent document revision should confirm.");
        var classificationProof = TitckPublicationEvidence.VerifyGuidanceHeaders(classification, "synthetic",
            "sinir teskil eden urunlere kud-klvz-06-rev.02 3. revizyon yururluk tarihi 11.10.2024",
            "kud-klvz-06 30/04/2014 11.10.2024 03 2/14");
        if (!classificationProof.RevisionConflict || classificationProof.CoverRevision != 2 || classificationProof.Revision != 3)
            throw new Exception("Publisher's cover and internal revision discrepancy must remain visible.");
        Expect("identity-unverified", () => TitckPublicationEvidence.VerifyGuidanceHeaders(classification, "synthetic",
            "sinir teskil eden urunlere kud-klvz-06-rev.02 3. revizyon yururluk tarihi 11.10.2024",
            "kud-klvz-11 30/04/2014 11.10.2024 03 2/14"));
        Expect("identity-unverified", () => TitckPublicationEvidence.ReadGuidance(claims, Bytes("not a PDF"), CancellationToken.None));

        Console.WriteLine("TITCK publications OK · official link and identity · Gazette effective date · independent guide revision evidence");
    }

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new Exception($"Expected source failure: {code}");
    }
}
