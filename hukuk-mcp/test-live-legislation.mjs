import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { resolve } from "node:path";
import { createInterface } from "node:readline";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-legislation.mjs ASSEMBLY STATE_DIRECTORY [case ...]");
const cases = [
    ["date", { source: "resmigazete", query: "2026-11-03" }, row => row.details.issueNumber === "33419"],
    ["number", { source: "resmigazete", query: "2026-11-03", filters: { issueNumber: 33419 } },
        row => row.details.supplement === "0" && row.details.issueNumber === "33419"],
    ["archive-number", { source: "resmigazete", query: "23359" },
        row => row.details.issueNumber === "23359" && row.decisionDate === "1998-06-01"],
    ["supplement", { source: "resmigazete", query: "2026-10-27", filters: { issueNumber: 33413, supplement: 1 } },
        row => row.details.supplement === "1" && row.details.issueNumber === "33413"],
    ["proposal", { source: "tbmm-teklif", query: "2/2239" },
        row => row.esasNo === "2/2239" && row.url.endsWith("/cc07c843-0c29-4bf5-9187-019054a60bee")],
    ["proposal-text", { source: "tbmm-teklif", query: "öğretmenlik mesleği" },
        row => row.url.startsWith("https://www.tbmm.gov.tr/Yasama/KanunTeklifi/") && !!row.esasNo && !!row.decisionDate],
    ["rationale", { source: "tbmm-gerekce", query: "cc07c843-0c29-4bf5-9187-019054a60bee",
        filters: { rationaleText: "eğitim sistemimizin" } }, row => row.state === "rationale-excerpt" && !!row.sha256 && !!row.details.page],
    ["minutes", { source: "tbmm-tutanak", query: "öğretmenlik mesleği",
        filters: { period: 28, from: "2024-06-01", to: "2024-07-31" } }, row => !!row.decisionDate && !!row.details.page && !!row.details.excerpt],
    ["committee", { source: "tbmm-komisyon", query: "143", filters: { period: 28 } },
        row => row.details.reportNumber === "143" && row.decisionDate === "2024-07-09"],
    ["history-before", { source: "mevzuat-surum", query: "6100 madde 127", filters: { effectiveOn: "2020-07-27" } },
        row => row.details.effectiveThrough === "2020-07-27" && !row.text.includes("cevap süresinin bitiminden")],
    ["history-after", { source: "mevzuat-surum", query: "6100 madde 127", filters: { effectiveOn: "2020-07-28" } },
        row => row.details.enactment === "7251" && row.text.includes("cevap süresinin bitiminden")],
    ["history-346", { source: "mevzuat-surum", query: "6100 madde 346", filters: { effectiveOn: "2024-06-01" } },
        row => row.details.enactment === "7499" && row.text.includes("iki hafta") && !!row.details.transition],
    ["ek34-43-before", { source: "mevzuat-surum", query: "6100 madde 43", filters: { effectiveOn: "2024-05-31" } },
        row => row.details.textProvenance === "official-original-extract" && row.text.includes("tefhim veya") &&
            row.text.includes("bir hafta") && row.details.effectiveThrough === "2024-05-31"],
    ["ek34-43-after", { source: "mevzuat-surum", query: "6100 madde 43", filters: { effectiveOn: "2024-06-01" } },
        row => row.details.enactment === "7499" && row.details.reviewedThrough === "2024-06-01" &&
            row.details.sourceDocumentYears === "2011,2024" && row.details.evidenceObservedOn === "2026-11-30" &&
            row.text.includes("tebliği tarihinden itibaren iki hafta") && !row.text.includes("tefhim veya") &&
            row.details.textProvenance === "locally-reconstructed-from-official-texts"],
    ["ek34-44-after", { source: "mevzuat-surum", query: "6100 madde 44", filters: { effectiveOn: "2024-06-01" } },
        row => row.details.enactment === "7499" && row.text.includes("iki hafta içinde temyiz") && !!row.details.transition],
    ["ek34-317-after", { source: "mevzuat-surum", query: "6100 madde 317", filters: { effectiveOn: "2020-07-28" } },
        row => row.details.enactment === "7251" && row.details.changeArticle === "31" &&
            row.text.includes("cevap süresinin bitiminden itibaren işlemeye başlamak") && row.details.reuseBasis === "FSEK 31"],
    ["ek34-chain", { source: "resmigazete-zincir", query: "6100 madde 317" },
        row => row.details.enactment === "7251" && row.details.gazetteIssue === "31199" &&
            row.details.textProvenance === "official-amendment-extract" &&
            row.details.gazettePdfEvidenceUrl.endsWith("/20200728.pdf")],
    ["chain", { source: "resmigazete-zincir", query: "6100 madde 346" },
        row => row.details.enactment === "7499" && row.details.gazetteIssue === "32487" &&
            row.details.effectiveFrom === "2024-06-01" && row.details.publicationDate === "2024-03-12" &&
            !!row.details.transition && row.details.gazettePdfEvidenceUrl.endsWith("/20240312.pdf")],
    ["chain-127", { source: "resmigazete-zincir", query: "6100 madde 127" },
        row => row.details.enactment === "7251" && row.details.gazetteIssue === "31199" &&
            row.details.gazettePdfEvidenceUrl.endsWith("/20200728.pdf")],
    ["chain-gazette", { source: "resmigazete", query: "2024-03-12", filters: { issueNumber: 32487 } },
        row => row.details.issueNumber === "32487"],
    ["chain-gazette-7251", { source: "resmigazete", query: "2020-07-28", filters: { issueNumber: 31199 } },
        row => row.details.issueNumber === "31199"],
    ["article-location", { source: "kanun", query: "Kusurlu ve hukuka aykırı", filters: { searchIn: "content", lawNumber: "6098" } },
        row => row.details.article === "madde 49" && row.details.startPage === "9"],
    ["ek06-mbs", { source: "kanun", query: "6098 madde 49" },
        (row, value) => row.esasNo === "6098" && value.article?.address === "madde 49" &&
            value.article?.text.includes("ahlaka aykırı bir fiille") && value.article?.startPage === 9],
    ["ek06-uyap-tree", { source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098" } },
        row => row.details?.articleAddress && typeof row.details?.sectionPath === "string" && row.details?.sourceUpdatedAt &&
            row.esasNo === "6098" && !row.text],
    ["ek06-uyap-range", { source: "uyap-mevzuat", query: "103273",
        filters: { lawNumber: "6098", articleFrom: "49", articleTo: "50" } },
        (row, value) => row.details?.articleAddress === "madde 49" && row.text.includes("ahlaka aykırı bir fiille") &&
            value.sources.map(item => item.details.articleAddress).join(",") === "madde 49,madde 50"],
    ["ek06-uyap-paragraph", { source: "uyap-mevzuat", query: "103273",
        filters: { lawNumber: "6098", articleFrom: "49", paragraph: 2 } },
        row => row.details?.articleAddress === "madde 49" && row.details?.paragraph === "2" &&
            /ahlaka aykırı/u.test(row.text) && !/kusurlu ve hukuka aykırı/i.test(row.text)],
    ["ek06-uyap-content", { source: "uyap-mevzuat", query: "103273",
        filters: { lawNumber: "6098", documentText: "ahlaka aykırı bir fiille" } },
        row => row.details?.articleAddress === "madde 49" && /ahlaka aykırı bir fiille/u.test(row.text)],
    ["ek06-uyap-clause", { source: "uyap-mevzuat", query: "103103",
        filters: { lawNumber: "6100", articleFrom: "119", paragraph: 1, clause: "a" } },
        row => row.details?.articleAddress === "madde 119" && row.details?.clause === "a" &&
            /mahkemenin adı/iu.test(row.text) && !/davalının adı/iu.test(row.text)],
    ["ek06-uyap-hmk127", { source: "uyap-mevzuat", query: "103103", filters: { lawNumber: "6100", articleFrom: "127" } },
        row => row.details?.articleAddress === "madde 127" && /cevap süresinin bitiminden/u.test(row.text)],
    ["ek20-masak", { source: "masak", query: "yetkili-muesseseler", filters: { from: "2025-09-12", to: "2025-09-12" } },
        row => row.details?.versionLabel === "2.0" && row.details?.versionPdfPage === "2" && row.sha256.length === 64],
    ["ek10-gib-law", { source: "gib", query: "193", filters: { lawNumber: "193" } },
        row => row.details?.documentKind === "kanun" && row.details?.gazetteNumber === "10700" &&
            row.decisionDate === "1961-01-06" && row.sha256.length === 64],
    ["ek10-gib-ruling", { source: "gib", query: "445/ozelge/39148", filters: { lawNumber: "6802" } },
        row => row.details?.documentKind === "ozelge" && row.decisionDate === "2026-11-04" && row.sha256.length === 64],
    ["ek10-gib-circular", { source: "gib", query: "444/sirkuler/1142", filters: { lawNumber: "3568" } },
        row => row.details?.documentKind === "sirkuler" && row.decisionDate === "2026-05-21" && row.sha256.length === 64],
    ["ek10-gib-vuk", { source: "gib", query: "434/sirkuler/1132", filters: { lawNumber: "213" } },
        row => row.details?.documentKind === "sirkuler" && row.decisionDate === "2025-12-25" &&
            row.details?.documentNumber === "VUK-194/2025-15" && row.sha256.length === 64],
    ["ek12-btk", { source: "btk", query: "2026/DK-ETD/217" },
        row => row.kararNo === "2026/DK-ETD/217" && row.decisionDate === "2026-09-15" && row.sha256.length === 64],
    ["ek12-bddk", { source: "bddk", query: "11257" },
        row => row.kararNo === "11257" && row.decisionDate === "2025-08-21" && row.sha256.length === 64],
    ["ek12-bddk-institution", { source: "bddk", query: "kurum 10849" },
        row => row.kararNo === "10849" && row.decisionDate === "2024-02-15" && row.sha256.length === 64],
    ["ek12-epdk", { source: "epdk", query: "elektrik-tarife 7602" },
        (row, value) => row.kararNo === "7602" && row.decisionDate === "2017-12-28" &&
            value.status === "partial" && row.details?.sector === "electricity" &&
            row.details?.attachmentVerification === "first-page-no-text" &&
            row.details?.proof === "official-index-linked-document" && row.sha256.length === 64],
    ["ek12-epdk-modern", { source: "epdk", query: "elektrik-tarife 14013" },
        row => row.kararNo === "14013" && row.decisionDate === "2025-12-11" &&
            row.details?.gazetteIssue === "33110" && row.details?.proof === "official-document-verified" &&
            row.sha256.length === 64],
    ["ek22-payment-law", { source: "tcmb-payments", query: "6493" },
        row => row.esasNo === "6493" && row.details?.gazetteIssue === "28690" && row.sha256.length === 64],
    ["ek22-payment-amendment", { source: "tcmb-payments", query: "2025-12-31", filters: { issueNumber: 33124 } },
        row => row.details?.editionKind === "amendment" && row.details?.amendsGazetteIssue === "31676" && row.sha256.length === 64],
    ["ek24-consumer-council", { source: "consumer-council", query: "toplantı 30" },
        row => row.decisionDate === "2026-09-29" && row.details?.meetingNumber === "30" &&
            row.details?.bindingLevel === "advisory" && row.sha256.length === 64],
    ["ek06-gazette", { source: "resmigazete", query: "2011-02-04", filters: { issueNumber: 27836 } },
        row => row.details.issueNumber === "27836" && row.decisionDate === "2011-02-04"],
    ["decree", { source: "kanun", query: "Cumhurbaşkanlığı Teşkilatı", filters: { legislationType: "cumhurbaskanligi-kararnamesi" } },
        row => row.legislationType === "cumhurbaskanligi-kararnamesi"],
    ["decree-law", { source: "kanun", query: "Devlet Memurları", filters: { legislationType: "kanun-hukmunde-kararname" } },
        row => row.legislationType === "kanun-hukmunde-kararname" && row.esasNo === "375"],
    ["repealed-law", { source: "kanun", query: "Borçlar Kanunu", filters: { legislationType: "mulga-kanun" } },
        row => row.legislationType === "mulga-kanun" && row.esasNo === "818"],
    ["ekap-bulletin", { source: "ekap-bulletin", query: "2026-11-26", filters: { procurementType: "hizmet" } },
        (row, value) => row.details.bulletinSection === "ilan" && row.decisionDate === "2026-11-26" &&
            value.sources.some(other => other.details.bulletinSection === "sonuc" && !!other.sha256)],
    ["ek02-preliminary", { source: "ekap-bulletin", query: "2023-01-11", filters: { procurementType: "danismanlik", ikn: "2023/22977" } },
        (row, value) => value.status === "ok" && value.sources.length === 1 && row.details?.ikn === "2023/22977" &&
            row.details?.noticeType === "on-ilan" && row.details?.matchPage === "4" && row.details?.referencePage === "2" &&
            row.details?.fileName === "BULTEN_11012023_DANISMANLIK.pdf" && /^[a-f0-9]{64}$/.test(row.sha256)],
    ["ekap-belen-bulletin", { source: "ekap-bulletin", query: "2026-09-17", filters: { procurementType: "mal", ikn: "2026/1621650" } },
        (row, value) => row.details.bulletinSection === "ilan" && row.details.ikn === "2026/1621650" &&
            row.details.noticeType === "ilk-ilan" && row.details.matchPage === "47" && row.details.referencePage === "2" &&
            row.decisionDate === "2026-09-17" && row.details.fileName === "BULTEN_17092026_MAL.pdf" &&
            value.status === "partial" && value.total == null && /^[a-f0-9]{64}$/.test(row.sha256)],
    ["kik-board", { source: "kik-decisions", query: "2026/UM.IV-2866" },
        row => row.kararNo === "2026/UM.IV-2866" && row.decisionDate === "2026-11-18"],
    ["ekap-tender", { source: "ekap-tenders", query: "2026/1621650" },
        row => row.esasNo === "2026/1621650" && !!row.details?.noticeDate],
    ["ek03-edevlet-detail", { source: "ekap-tenders", query: "edevlet: 2023/22977" },
        (row, value) => row.esasNo === "2023/22977" && row.details?.publisherRoute === "e-devlet" &&
            row.details?.noticeType === "Ön İlan" && row.details?.noticeDate === "2023-01-11" && row.details?.bulletinPage === "4" &&
            value.sources.some(other => other.details?.noticeType === "İptal İlanı" && other.decisionDate === "2023-03-03") &&
            value.sources.some(other => other.details?.noticeType === "İhale İlanı" && other.decisionDate === "2023-01-31") &&
            new URL(row.url).hostname === "www.turkiye.gov.tr" && /^[a-f0-9]{64}$/.test(row.sha256)],
    ["spk-bulletin", { source: "spk", query: "2026/86", filters: { bulletinText: "sermaye artırımı" } },
        row => row.details.issueNumber === "2026/86" && row.decisionDate === "2026-11-27" && !!row.details.matchPages && !!row.sha256],
    ["spk-index-page", { source: "spk", query: "2026/55", page: 2, filters: { bulletinText: "Pay satış bilgi formu" } },
        row => row.details.issueNumber === "2026/55" && new URL(row.details.indexUrl).searchParams.get("s") === "2" && !!row.details.matchPages],
    ["advertising-bulletin", { source: "advertising-board", query: "373", filters: { bulletinText: "İLETİŞİM HİZMETLERİ" } },
        row => row.details.issueNumber === "373" && row.details.meetingDate === "2026-09-10" && row.details.matchPages?.split(",").includes("1")],
    ["insurance-bulletin", { source: "insurance", query: "67", filters: { bulletinText: "Hakem Listesi" } },
        row => row.details.series === "e-bulten" && row.details.matchPages === "1" && !!row.sha256],
    ["insurance-journal", { source: "insurance", query: "66",
        filters: { bulletinSeries: "hakem-karar-dergisi", bulletinText: "K-2026/343892" } },
        row => row.details.series === "hakem-karar-dergisi" && row.details.matchPages?.split(",").includes("2")],
    ["audit-central", { source: "sayistay-audit", query: "Adalet Bakanlığı", filters: { auditCategory: "genel-butce", auditYear: 2024 } },
        row => row.details.institution === "ADALET BAKANLIĞI" && validAuditReport(row, "2024")],
    ["audit-municipality", { source: "sayistay-audit", query: "Etimesgut Belediyesi", filters: { auditCategory: "belediye", auditYear: 2024 } },
        row => row.details.institution === "ANKARA ETİMESGUT BELEDİYESİ" && validAuditReport(row, "2024") &&
            row.details.findingPdfPage === "22" && row.details.opinionPdfPage === "22"],
].filter(([name]) => selected.length === 0 ? name !== "ekap-belen-bulletin" &&
    !name.startsWith("audit-") && !/^ek[0-9]{2}-/.test(name) : selected.includes(name));

function validAuditReport(row, year) {
    return row.details.auditYear === year && Number(row.details.findingPdfPage) > 1 &&
        Number(row.details.opinionPdfPage) > 1 && /^[a-f0-9]{64}$/.test(row.sha256) &&
        new URL(row.url).pathname.startsWith("/reports/download/");
}
assert.ok(cases.length > 0, "No cases selected.");
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...cases.flatMap(([, input]) => ["--approve-search", JSON.stringify(input)])], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 210_000);
let id = 0;
let tbkMbsArticle;
const send = fields => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...fields }) + "\n");

async function request(method, params) {
    send({ id: ++id, method, params });
    const next = await output.next();
    assert.equal(next.done, false);
    const reply = JSON.parse(next.value);
    assert.equal(reply.id, id);
    assert.ok(reply.result, JSON.stringify(reply.error));
    return reply.result;
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "legislation-check", version: "1" } });
    send({ method: "notifications/initialized" });
    const pacing = livePacer();
    for (const [name, input, verify] of cases) {
        const destinations = legislationDestinations(input);
        await pacing.before(destinations);
        const parameters = { name: "public_search", arguments: input };
        const result = await request("tools/call", parameters);
        pacing.after(destinations);
        const value = JSON.parse(result.content[0].text);
        if (input.source === "ekap-bulletin") {
            assert.equal(result.isError, true);
            assert.equal(value.code, "manual-source");
            assert.equal(value.guidance.localEvidence.command, "public_local_search");
            console.log(JSON.stringify({ name, status: value.code, localTool: value.guidance.localEvidence.command }));
            continue;
        }
        const first = value.sources?.find(row => row.source === input.source && verify(row, value));
        if (result.isError || !first) {
            console.log(JSON.stringify({ name, code: value.code, status: value.status, message: value.message, retryAt: value.retryAt,
                records: value.sources?.length, recordState: value.sources?.[0]?.state,
                audit: input.source === "sayistay-audit" ? value.sources?.map(row => row.details) : undefined }));
            process.exitCode = 1;
        } else {
            const repeat = JSON.parse((await request("tools/call", parameters)).content[0].text);
            assert.equal(repeat.cached, true);
            if (name === "ek06-mbs") tbkMbsArticle = articleText(value.article.text, 49);
            const matchingMbs = name === "ek06-uyap-range" && tbkMbsArticle
                ? articleText(first.text, 49) === tbkMbsArticle : undefined;
            if (matchingMbs === false) process.exitCode = 1;
            console.log(JSON.stringify({ name, total: value.total, records: value.sources.length, number: first.esasNo,
                date: first.decisionDate, page: first.details?.page ?? first.details?.matchPage, matchPages: first.details?.matchPages,
                pdfPages: first.details?.pdfPages, noticeType: first.details?.noticeType,
                referencePage: first.details?.referencePage, url: first.url, cachedRepeat: repeat.cached,
                article: name === "ek06-mbs" ? { address: value.article.address, startPage: value.article.startPage,
                    endPage: value.article.endPage, sha256: value.article.textSha256 } : undefined,
                uyap: input.source === "uyap-mevzuat" ? { address: first.details.articleAddress,
                    updatedAt: first.details.sourceUpdatedAt, articleUpdatedAt: first.details.articleSourceUpdatedAt,
                    paragraph: first.details.paragraph, clause: first.details.clause,
                    matchingMbs } : undefined,
                publication: ["masak", "tcmb-payments", "consumer-council", "gib",
                    "btk", "bddk", "epdk"].includes(input.source) ? first.details : undefined,
                audit: input.source === "sayistay-audit"
                    ? { ...first.details, status: value.status, sha256: first.sha256 }
                    : undefined }));
        }
    }
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}

function legislationDestinations({ source, query }) {
    if (source === "mevzuat-surum") return ["cdn.tbmm.gov.tr"];
    if (source === "resmigazete-zincir") return ["cdn.tbmm.gov.tr", "www.resmigazete.gov.tr", "resmigazete.gov.tr"];
    if (source === "resmigazete") return ["www.resmigazete.gov.tr", "resmigazete.gov.tr"];
    if (source.startsWith("tbmm-")) return ["www.tbmm.gov.tr", "cdn.tbmm.gov.tr"];
    if (source === "ekap-bulletin") return ["ekap.kik.gov.tr"];
    if (source === "ekap-tenders" && query.startsWith("edevlet:")) return ["www.turkiye.gov.tr"];
    if (source === "ekap-tenders" || source === "kik-decisions") return ["ekapv2.kik.gov.tr"];
    return [source];
}

function articleText(text, number) {
    const header = new RegExp(`^MADDE\\s+${number}\\s*[-–—:]\\s*`, "iu");
    return text.normalize().trim().replace(header, "").replace(/\s+/gu, " ").trim();
}
