using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using AcikDava.HukukMcp;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

internal static class LaborPublicationChecks
{
    private const string StandardTitle = "Finansal Tablolara İlişkin Görüş Oluşturma ve Raporlama";

    internal static void Run()
    {
        SgkIdentityAndExcerpt();
        SgkPublishedDirectory();
        IskurDirectoryAndEdition();
        IskurArchiveRequest().GetAwaiter().GetResult();
        KgkAccountingPeriod();
        Console.WriteLine("Labor publications OK · SGK index and evidence · İŞKUR exact ZIP member, approval and cooldown · KGK accounting year versus amendment");
    }

    private static void SgkPublishedDirectory()
    {
        const string page = """
            <div class="well h3 alignCenter">SOSYAL GÜVENLİK KURUMU BAŞKANLIĞI Mevzuatı Listesi</div>
            <form id="ListeForm" action="/Home/Kurum/22620739"></form>
              <div class="panel" data-id="3"><h3 class="panel-title">Kurum Yönetmelikleri<span class="badge">0</span></h3></div>
              <div class="panel" data-id="5"><h3 class="panel-title">Kurum Genelgeleri <span class="badge">2</span></h3>
                <table>
                  <tr class="trMain"><td><div class="col-md-8"><b>
                    <a href="/Home/Goster/190673"><span class="badge">2022/14</span></a>
                    <a href="https://kms.kaysis.gov.tr/Home/Goster/190673">2024-2028 STRATEJİK PLAN GENELGESİ</a>
                  </b></div></td></tr>
                  <tr class="trMain"><td><div class="col-md-8"><b>
                    <a href="/Home/Goster/190674">SAYISI DİZİNDE BULUNMAYAN GENELGE</a>
                  </b></div></td></tr>
                </table>
              </div>
            """;
        var index = new Uri(LaborPublicationAddresses.SgkIndex);
        var rows = SgkCircularDirectory.Read(index, Bytes(page));
        var selector = LaborPublicationQuery.Parse(LaborStandardsSearchClient.Sgk, "dizin:2022/14");
        if (rows is not [var identified, { Number: "" }] || selector is not { Directory: true } ||
            !selector.Matches(identified) || selector.Matches(rows[1]) || identified.DocumentDate is not null ||
            identified.Address.AbsoluteUri != "https://kms.kaysis.gov.tr/Home/Goster/190673")
            throw new Exception("SGK public directory did not preserve the index-only identity.");
        LaborStandardsSearchClient.Validate(LaborStandardsSearchClient.Sgk, "dizin:*", 2, new());
        ExpectFailure("unsupported-filter", () => LaborStandardsSearchClient.Validate(
            LaborStandardsSearchClient.Sgk, "dizin:*", 1, new(From: "2022-01-01")));
        ExpectFailure("source-changed", () => SgkCircularDirectory.Read(index, Bytes(
            page.Replace("/Home/Goster/190673\"><span", "/Home/Goster/190675\"><span", StringComparison.Ordinal))));
        ExpectFailure("source-changed", () => SgkCircularDirectory.Read(index, Bytes(
            page.Replace("https://kms.kaysis.gov.tr/Home/Goster/190673", "https://invalid.example/Home/Goster/190673",
                StringComparison.Ordinal))));
        ExpectFailure("source-changed", () => SgkCircularDirectory.Read(index, Bytes(
            page.Replace("22620739", "22620740", StringComparison.Ordinal))));
        ExpectFailure("source-changed", () => SgkCircularDirectory.Read(index, Bytes(
            page.Replace("badge\">2</span>", "badge\">3</span>", StringComparison.Ordinal))));
    }

    private static void SgkIdentityAndExcerpt()
    {
        var source = LaborStandardsSearchClient.Sgk;
        var circular = LaborPublicationAddresses.SgkSelected.Single(row => row.Number == "2022/14");
        var markup = LaborPublicationEvidence.Normalize("Sosyal Güvenlik Kurumu Başkanlığı Tarih: 07.07.2022 GENELGE 2022/14");
        if (!LaborPublicationEvidence.VerifyHeader(source, circular, "hash", markup).Verified ||
            LaborPublicationEvidence.VerifyHeader(source, circular, "hash", "") is not
                { Verified: false, AttachmentVerification: LaborPublicationEvidence.NoHeaderText } ||
            LaborPublicationEvidence.VerifyHeader(source, circular, "hash", "genelge 2022/14") is not
                { Verified: false, AttachmentVerification: LaborPublicationEvidence.HeaderIdentityIncomplete })
            throw new Exception("SGK’s scan or matching circular had an incorrect evidence classification.");
        ExpectFailure("identity-unverified", () => LaborPublicationEvidence.VerifyHeader(source, circular, "hash",
            markup.Replace("2022/14", "2022/15", StringComparison.Ordinal)));

        var excerpt = LaborPublicationAddresses.SgkSelected.Single(row => row.Kind == LaborPublication.RegulationExcerpt);
        var header = LaborPublicationEvidence.Normalize($"5 Aralık 2017 SALI Resmî Gazete Sayı : 30261 YÖNETMELİK {excerpt.Title} MADDE 28 – Aynı Yönetmeliğe");
        var proof = LaborPublicationEvidence.VerifyHeader(source, excerpt, "hash", header);
        if (!proof.Verified || proof.GazetteIssue != "30261" || proof.GazettePublishedOn != new DateOnly(2017, 12, 5) ||
            proof.DocumentDate is not null)
            throw new Exception("SGK reused a Gazette date as a document date.");
    }

    private static void IskurDirectoryAndEdition()
    {
        var source = LaborStandardsSearchClient.Iskur;
        var current = LaborPublicationAddresses.IskurCurrentCircularPath;
        var markup = $"""
            <div class="contentAreaForPages"><p>Aktif İşgücü Hizmetlerine İlişkin Mevzuat</p>
            <ul><li><a href="{current}">Örnek Genelge</a></li>
            <li><a href="https://invalid.example/medya/abcdef01/nuisance.pdf">Örnek Yönetmelik</a></li>
            <li><a href="/medya/abcdef01/arsiv.zip">Genelge</a></li></ul></div>
            """;
        var rows = IskurPublicationIndex.Read(new(LaborPublicationAddresses.IskurIndex), Bytes(markup));
        var currentQuery = LaborPublicationQuery.Parse(source, "2025/1");
        if (rows is not [var currentRow] || currentQuery is null || currentQuery.Archive || !currentQuery.Matches(currentRow))
            throw new Exception("İŞKUR did not preserve the recognized edition, or accepted a foreign link.");
        var archived = LaborPublicationAddresses.IskurArchive.Single();
        var heading = LaborPublicationEvidence.Normalize(
            $"Genel Müdürlük Makamının 22.01.2024 tarih ve 15354006 sayılı Olurları ile {archived.Title} (2024/1)");
        var proof = LaborPublicationEvidence.VerifyHeader(source, archived, "hash", heading);
        if (!proof.Verified || proof.Number != "2024/1" || proof.VersionAsOf != new DateOnly(2024, 1, 22) ||
            proof.DocumentDate is not null || proof.ApprovalNumber != "15354006")
            throw new Exception("İŞKUR confused the consolidated approval date with the circular date.");
        ExpectFailure("identity-unverified", () => LaborPublicationEvidence.VerifyHeader(source, archived, "hash",
            heading.Replace("22.01.2024", "23.01.2024", StringComparison.Ordinal)));
        ExpectFailure("identity-unverified", () => LaborPublicationEvidence.VerifyHeader(source, archived, "hash",
            heading.Replace("15354006", "15354007", StringComparison.Ordinal)));
    }

    private static async Task IskurArchiveRequest()
    {
        const string source = LaborStandardsSearchClient.Iskur;
        var state = Directory.CreateTempSubdirectory("hukuk-mcp-iskur-");
        try
        {
            using var handler = new IskurArchiveHandler();
            using var http = new HttpClient(handler);
            var clock = TimeProvider.System;
            var client = new LaborStandardsSearchClient(new(http, new(state.FullName, clock), clock), clock);
            var authorizations = 0;
            var browse = await client.Search(new(source, "arsiv:*", 1, new()), () => authorizations++, CancellationToken.None);
            if (handler.Calls != 0 || browse.Documents.Single().Details?["proof"] != "official-selected-catalogue")
                throw new InvalidOperationException("İŞKUR archive browsing unexpectedly downloaded a document.");

            var query = new SearchRequest(source, "arsiv:2024/1", 1, new());
            var refused = await client.Search(query, () => authorizations++, CancellationToken.None);
            var row = refused.Documents.Single();
            if (handler.Calls != 1 || authorizations != 1 || refused.IncompleteReason is null || row.Sha256 != "" ||
                row.Details is not { } details || details["proof"] != "official-selected-catalogue" ||
                details["documentVerificationError"] != "rate-limited" || !details.ContainsKey("documentRetryAt"))
                throw new InvalidOperationException("İŞKUR archive cooldown discarded or overstated the known citation.");

            var duringCooldown = await client.Search(query, () => authorizations++, CancellationToken.None);
            if (handler.Calls != 1 || authorizations != 1 || duringCooldown.IncompleteReason is null)
                throw new InvalidOperationException("İŞKUR archive ignored the persisted cooldown.");

            using var readable = new IskurArchiveHandler { AllowArchive = true };
            using var acceptingHttp = new HttpClient(readable);
            var acceptingClient = new LaborStandardsSearchClient(
                new(acceptingHttp, new(Path.Combine(state.FullName, "success"), clock), clock), clock);
            var result = await acceptingClient.Search(query, () => authorizations++, CancellationToken.None);
            var verified = result.Documents.Single();
            if (readable.Calls != 1 || authorizations != 2 || result.IncompleteReason is not null ||
                verified.Sha256 != readable.PdfSha256 || verified.DecisionDate != "" || verified.Details is not { } proof ||
                proof["proof"] != "official-document-verified" || proof["versionApprovalNumber"] != "15354006" ||
                proof["versionAsOf"] != "2024-01-22" || proof["pageCount"] != "1" ||
                proof["archiveEntryPath"] != IskurArchiveDocument.EntryPath ||
                verified.Url != IskurArchiveDocument.Address.AbsoluteUri)
                throw new InvalidOperationException("İŞKUR archive did not establish exact PDF cover evidence.");

            var document = Bytes("sentetik");
            ExpectFailure("identity-unverified", () => IskurArchiveDocument.ReadPdf(
                Zip(document, IskurArchiveDocument.EntryPath, IskurArchiveDocument.EntryPath), CancellationToken.None)
                .GetAwaiter().GetResult());
            ExpectFailure("identity-unverified", () => IskurArchiveDocument.ReadPdf(
                Zip(document, "../" + IskurArchiveDocument.EntryPath), CancellationToken.None).GetAwaiter().GetResult());
        }
        finally
        {
            state.Delete(recursive: true);
        }
    }

    private sealed class IskurArchiveHandler : HttpMessageHandler
    {
        internal int Calls { get; private set; }
        internal bool AllowArchive { get; init; }
        internal string? PdfSha256 { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            var edition = LaborPublicationAddresses.IskurArchive.Single();
            if (request.Method != HttpMethod.Get || request.RequestUri != edition.Address ||
                request.Headers.Accept.Single().MediaType != IskurArchiveDocument.Media)
                throw new InvalidOperationException("İŞKUR archive requested an unexpected address or media type.");
            if (!AllowArchive)
            {
                var limited = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(2));
                return Task.FromResult(limited);
            }

            var builder = new PdfDocumentBuilder();
            var font = builder.AddStandard14Font(Standard14Font.Helvetica);
            var page = builder.AddPage(PageSize.A4);
            page.AddText("Genel Mudurluk Makaminin 22.01.2024 tarih ve 15354006 sayili Olurlari ile", 10, new PdfPoint(30, 700), font);
            page.AddText("Aktif Isgucu Hizmetlerinin Yurutulmesine Iliskin Usul ve Esaslar Hakkinda Genelge (2024/1)",
                10, new PdfPoint(30, 680), font);
            var pdf = builder.Build();
            PdfSha256 = Convert.ToHexStringLower(SHA256.HashData(pdf));
            var content = new ByteArrayContent(Zip(pdf, "alternate.pdf", IskurArchiveDocument.EntryPath));
            content.Headers.ContentType = new MediaTypeHeaderValue(IskurArchiveDocument.Media);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }

    private static byte[] Zip(byte[] content, params string[] paths)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true,
            CodePagesEncodingProvider.Instance.GetEncoding(857)))
        {
            foreach (var path in paths)
            {
                using var payload = archive.CreateEntry(path).Open();
                payload.Write(content);
            }
        }
        return buffer.ToArray();
    }

    private static void KgkAccountingPeriod()
    {
        var index = new Uri(LaborPublicationAddresses.KgkIndex);
        var archive = KgkStandardIndex.Versions(index, Bytes("""
            <div class="v2-page-content"><a data-href="/DynamicContentDetail/11821/TDS-2025-Seti">TDS 2025 Seti</a>
            <a data-href="/DynamicContentDetail/12046/TDS-2026-Seti">TDS 2026 Seti</a>
            <a data-href="/DynamicContentDetail/12046/TDS-2027-Seti">TDS 2028 Seti</a>
            <a data-href="https://invalid.example/DynamicContentDetail/190/TDS-2027-Seti">TDS 2027 Seti</a></div>
            """));
        if (archive is not [{ VersionYear: 2026 }, { VersionYear: 2025 } edition])
            throw new Exception("KGK versions were not restricted to the correct official year and site.");
        var rows = KgkStandardIndex.ReadSet(edition, Bytes($"""
            <div class="v2-page-title">TDS 2025 Seti</div><div class="v2-page-content">
            <p>01.01.2025-31.12.2025 hesap döneminin denetiminde uygulanacak standartlar.</p>
            <table><tr><td>BDS 700</td><td><a href="href:Portalv2Uploads/files/TDS/BDS%20700_2025.pdf">{StandardTitle}</a></td></tr></table></div>
            """));
        var query = LaborPublicationQuery.Parse(LaborStandardsSearchClient.Kgk, "2025:BDS700");
        if (rows is not [var standard] || query?.VersionYear != 2025 || !query.Matches(standard) ||
            standard.PeriodFrom != new DateOnly(2025, 1, 1) || standard.PeriodTo != new DateOnly(2025, 12, 31))
            throw new Exception("KGK’s edition and accounting period were not verified from the publisher page.");
        var head = LaborPublicationEvidence.Normalize($"BAĞIMSIZ DENETİM STANDARDI 700 {StandardTitle}");
        var amendment = LaborPublicationEvidence.Normalize("12/02/2025 tarih ve 30002 sayılı Kurul Kararıyla 31/12/2024 tarihinde ve sonrasında başlayacak hesap dönemlerinin denetiminde uygulanmak üzere 23/02/2025 tarihli ve 32822 sayılı Resmî Gazete");
        var evidence = LaborPublicationEvidence.VerifyHeader(LaborStandardsSearchClient.Kgk, standard, "hash", head, amendment);
        if (evidence is not { Verified: true, AmendmentDecisionNumber: "30002", GazetteIssue: "32822" } ||
            evidence.AmendmentApplicablePeriodFrom != new DateOnly(2024, 12, 31) ||
            evidence.GazettePublishedOn != new DateOnly(2025, 2, 23) || evidence.DocumentDate is not null)
            throw new Exception("KGK collapsed the edition, amendment and Gazette publication date into one field.");
    }

    private static byte[] Bytes(string document) => Encoding.UTF8.GetBytes(document);

    private static void ExpectFailure(string expected, Action call)
    {
        try
        {
            call();
            throw new Exception($"The expected source failure {expected} did not occur.");
        }
        catch (ResearchFailure failure) when (failure.Code == expected) { }
    }
}
