import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { resolve } from "node:path";
import { createInterface } from "node:readline";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory, ...requested] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-publications.mjs ASSEMBLY SHARED_STATE [source ...]");
const verified = "official-document-verified";
const linked = "official-index-linked-document";
const index = "official-index-metadata";
const manual = { source: "turkpatent", query: "marka-sicil:2020/12345" };

const cases = [
    { source: "tihek", query: "2025/124", number: "2025/124", date: "2025-03-12",
        kind: "equality-decision", proof: verified, allowCooldown: true },
    { source: "kdk", query: "2017/2171", number: "4153", date: "2017-04-28",
        kind: "ombudsman-recommendation", proof: verified, details: { applicationNumber: "2017/2171" } },
    { source: "tbb", query: "2026/832", number: "2026/832", date: "2026-09-12",
        kind: "professional-discipline-decision", proof: verified, basis: "2026/769" },
    { source: "hsk", query: "disiplin: 63 A-1", number: "", date: "",
        kind: "judicial-discipline", proof: verified, details: { archiveLabel: "A-1", publicationLimitation: "publisher-anonymized" } },
    { source: "hsk", query: "etik: Karar-2", number: "", date: "", kind: "judicial-ethics", proof: verified,
        details: { archiveLabel: "Karar-2", publicationLimitation: "publisher-anonymized" } },
    { source: "public-ethics", query: "ihlal: 2022/18", number: "2022/18", date: "", kind: "public-ethics-violation",
        proof: verified, details: { decisionYear: "2022", publicationLimitation: "publisher-date-redacted" } },
    { source: "public-ethics", query: "ilke: 2024/108", number: "2024/108", date: "2024-09-10",
        kind: "public-ethics-principle", proof: linked, details: { publicationLimitation: "first-page-no-text" } },
    { source: "rtuk", query: "2026/42/4", number: "4", date: "2026-11-05",
        filters: { from: "2026-11-05", to: "2026-11-05" }, kind: "broadcast-board-decision", proof: verified,
        details: { meetingNumber: "2026/42" } },
    { source: "rtuk", query: "ilke: spor programları", number: "9", date: "2023-12-19",
        kind: "broadcast-principle-decision", proof: verified, details: { meetingNumber: "2023/50" } },
    { source: "seddk", query: "1399", number: "1399", date: "2025-11-26", kind: "board-decision", proof: verified },
    { source: "seddk", query: "emeklilik-yonetmelik:2023-09-26", number: "", date: "2023-09-26",
        kind: "regulation", proof: index, url: "https://www.resmigazete.gov.tr/eskiler/2023/09/20230926-2.htm" },
    { source: "seddk", query: "emeklilik-genelge:2024/13", number: "2024/13", kind: "circular", proof: linked },
    { source: "turkpatent", query: "cografi-isaret:233", number: "233", date: "2026-11-16",
        kind: "official-bulletin", proof: verified },
    { source: "turkpatent", query: "sicil:3069", number: "902", date: "2021-09-23",
        kind: "geographic-registration", proof: "official-registry-metadata",
        details: { applicationNumber: "C2020/440", portalRecordId: "3069" } },
    { ...manual, manualUrl: "https://www.turkpatent.gov.tr/research" },
];
const regulatoryCases = [
    { source: "sgk", query: "2022/14", number: "2022/14", kind: "circular", proof: linked,
        details: { documentDate: "2022-07-07" } },
    { source: "sgk", query: "yonetmelik:sosyal sigorta", kind: "regulation-excerpt", proof: verified,
        details: { gazettePublishedOn: "2017-12-05", gazetteIssue: "30261", excerptArticle: "28" } },
    { source: "iskur", query: "yonetmelik:aktif işgücü", kind: "regulation", proof: verified },
    { source: "iskur", query: "genelge:aktif işgücü", number: "2025/1", kind: "circular", proof: verified },
    { source: "kgk", query: "2025:BDS 700", number: "BDS 700", kind: "audit-standard", proof: verified,
        details: { versionYear: "2025", accountingPeriodFrom: "2025-01-01", accountingPeriodTo: "2025-12-31" } },
    { source: "kgk", query: "2026:BDS 700", number: "BDS 700", kind: "audit-standard", proof: verified,
        details: { versionYear: "2026", accountingPeriodFrom: "2026-01-01", accountingPeriodTo: "2026-12-31" } },
    { source: "tspb", query: "genelge:58", number: "58", date: "2026-08-19", kind: "tspb-circular", proof: verified },
    { source: "tspb", query: "mektup:959", number: "959", date: "2026-11-09", kind: "tspb-general-letter", proof: linked,
        details: { attachmentVerification: "first-page-no-text" } },
    { source: "spk-ilke", query: "i-SPK 128.31.a", number: "i-SPK.128.31.a", date: "2026-08-31",
        kind: "spk-principle-decision", proof: verified, details: { boardDecisionNumber: "53/1590", bulletinNumber: "2026/55" } },
    { source: "spk-ilke", query: "dosya:377", number: "i-SPK.128.30", date: "2026-08-27",
        kind: "spk-principle-decision", proof: verified, details: { documentForm: "principle-text" } },
    { source: "trade-registry-gazette", query: "ticaret sicili", manualUrl: "https://www.ticaretsicilgazetesi.gov.tr/", noApproval: true },
    { source: "kap", query: "bildirim", manualUrl: "https://www.kap.org.tr/tr/bildirim-sorgu", noApproval: true },
    { source: "mkk", query: "genel mektup", manualUrl: "https://www.mkk.com.tr/genel-mektuplar", noApproval: true },
    { source: "borsa-istanbul", query: "duyuru", manualUrl: "https://www.borsaistanbul.com/duyurular", noApproval: true },
];
const civicAndIndustryCases = [
    { source: "sbb-yillik", query: "2026", number: "2026", kind: "annual-presidential-programme", proof: verified,
        details: { programmeYear: "2026", gazettePublishedOn: "2025-10-30", gazetteIssue: "33062", approvalDecisionNumber: "10525" } },
    { source: "sbb-yillik", query: "2027", number: "2027", kind: "annual-presidential-programme", proof: verified,
        details: { programmeYear: "2027", gazettePublishedOn: "2026-10-27", gazetteIssue: "33413", approvalDecisionNumber: "11934" } },
    { source: "ysk", query: "2024/5", number: "2024/5", date: "2024-01-03", kind: "election-board-decision", proof: verified },
    { source: "inhak-aihm", query: "6783/18", number: "6783/18", date: "2025-01-21",
        kind: "ministry-translation-of-echr-decision", proof: verified,
        details: { originalUrl: "https://hudoc.echr.coe.int/eng?i=001-242033", courtOriginalMatched: "true" } },
    { source: "aym-political", query: "2026/63", number: "2026/63", date: "2026-03-26", basis: "2023/87",
        kind: "constitutional-court-political-party-decision", proof: index, filters: { esasNo: "2023/87" },
        details: { gazetteIssue: "33402", gazettePublishedOn: "2026-10-16" } },
    { source: "yok-thesis", query: "hukuk", manualUrl: "https://tez.yok.gov.tr/UlusalTezMerkezi/", noApproval: true },
    { source: "yok-thesis", query: "258146", number: "258146", date: "", requireHash: true,
        proof: "official-yok-thesis-number-search",
        details: { publicationYear: "2010", university: "GALATASARAY ÜNİVERSİTESİ", documentType: "Yüksek Lisans",
            language: "Türkçe", publicationStatus: "metadata-only", digestScope: "selected-metadata" } },
    { source: "yok-thesis", query: "başlık: Türk hukukunda karşılaştırmalı reklamlar", number: "258146", records: 2,
        date: "", requireHash: true, proof: "official-yok-thesis-title-search",
        details: { publicationYear: "2010", university: "GALATASARAY ÜNİVERSİTESİ", publicationStatus: "metadata-only" } },
    { source: "yok-thesis", query: "99999999", records: 0, expectedStatus: "no-results" },
    { source: "yok-thesis", query: "başlık: Türk hukukunda karşılaştırmalı reklamlar | yıl: 2010 | tür: Yüksek Lisans | dil: Türkçe",
        number: "258146", records: 1, date: "", requireHash: true, proof: "official-yok-thesis-title-search",
        details: { university: "GALATASARAY ÜNİVERSİTESİ", publicationYear: "2010", documentType: "Yüksek Lisans", language: "Türkçe" } },
    { source: "trade-remedy", query: "sorusturma:2026/22", kind: "trade-investigation",
        details: { gazetteNoticeNumber: "2026/22", gazetteIssue: "33285", gazettePublishedOn: "2026-06-19", gazetteProof: verified } },
    { source: "trade-remedy", query: "onlem:2022/8 | Hindistan", kind: "trade-measure",
        details: { gazetteNoticeNumber: "2022/8", gazetteIssue: "31770", gazettePublishedOn: "2022-03-06", gazetteProof: verified } },
    { source: "trade-safeguard", query: "onlem:2023/6", kind: "trade-measure",
        details: { gazetteNoticeNumber: "8693", gazetteIssue: "32588", gazettePublishedOn: "2024-06-30", gazetteProof: verified } },
    { source: "titck", query: "yonetmelik:40405", number: "40405", date: "2023-11-08", kind: "regulation",
        proof: verified, details: { effectiveOn: "2023-11-08", gazettePublishedOn: "2023-05-08", gazetteIssue: "32184", gazetteSupplement: "1" } },
    { source: "titck", query: "kilavuz:KÜD-KLVZ-11", number: "KÜD-KLVZ-11", kind: "guidance", proof: verified,
        details: { effectiveOn: "2024-10-08", announcedOn: "2024-10-14", revision: "6", coverRevision: "6", approvalNumber: "20490" } },
    { source: "titck", query: "kilavuz:KÜD-KLVZ-06", number: "KÜD-KLVZ-06", kind: "guidance",
        proof: "official-revision-conflict", expectedStatus: "partial",
        details: { effectiveOn: "2024-10-11", announcedOn: "2024-10-14", revision: "3", coverRevision: "2", approvalNumber: "20578" } },
];
const europeanCases = [
    { source: "eu-competition-data", query: "AT.40099", filters: { from: "2018-07-18", to: "2018-07-18" },
        basis: "AT.40099", date: "2018-07-18", proof: "commission-open-data-metadata",
        details: { caseCategory: "Antitrust", decisionType: "Prohibition Decision",
            documentUrl: "https://ec.europa.eu/competition/antitrust/cases/dec_docs/40099/40099_9993_3.pdf" } },
    { source: "ecli-nl", query: "ECLI:NL:HR:2016:764", number: "ECLI:NL:HR:2016:764", basis: "15/05941",
        date: "2016-04-29", proof: "official-ecli-nl-rdf",
        details: { documentKind: "Uitspraak", country: "NL", publicationDate: "2016-04-29" } },
    { source: "ecli-de", query: "ECLI:DE:BVerfG:2021:rs20210324.1bvr265618",
        number: "ECLI:DE:BVerfG:2021:rs20210324.1bvr265618", date: "2021-03-24", proof: "official-ecli-de-json",
        details: { country: "DE", publicationStatus: "metadata-only" } },
    { source: "ecli-at", query: "ECLI:AT:VWGH:2025:RA2025200093.L00",
        number: "ECLI:AT:VWGH:2025:RA2025200093.L00", basis: "Ra 2025/20/0093", date: "2025-06-30",
        proof: "official-ecli-at-ris-json", kind: "Text", details: { country: "AT", publicationStatus: "metadata-only" } },
    { source: "ecli-at", query: "ECLI:AT:VWGH:2025:RA2025010207.L01",
        number: "ECLI:AT:VWGH:2025:RA2025010207.L01", basis: "Ra 2025/01/0207", date: "2025-10-07",
        proof: "official-ecli-at-ris-json", kind: "Rechtssatz", details: { country: "AT", publicationStatus: "metadata-only" } },
    { source: "ecli-be", query: "ECLI:BE:GHCC:2022:ARR.014", number: "ECLI:BE:GHCC:2022:ARR.014",
        basis: "7502", date: "2022-02-03", proof: "official-ecli-be-judgment-pdf", requireHash: true,
        url: "https://fr.const-court.be/public/f/2022/2022-014f.pdf", details: { country: "BE", judgmentNumber: "14/2022" } },
    { source: "ecli-be", query: "ECLI:BE:GHCC:2022:ARR.001", number: "ECLI:BE:GHCC:2022:ARR.001",
        basis: "7421, 7422, 7423", date: "2022-01-13", proof: "official-ecli-be-judgment-pdf", requireHash: true,
        url: "https://fr.const-court.be/public/f/2022/2022-001f.pdf", details: { country: "BE", judgmentNumber: "1/2022" } },
    { source: "ecli-it", query: "ECLI:IT:COST:2024:192 | 2024-12-04 | T-240192", number: "ECLI:IT:COST:2024:192",
        date: "2024-11-14", proof: "official-italy-constitutional-gazette", requireHash: true,
        url: "https://www.gazzettaufficiale.it/eli/id/2024/12/04/T-240192/s1", details: { filedOn: "2024-12-03",
            gazetteIssue: "49", gazettePublishedOn: "2024-12-04", gazettePdfUrl: "https://www.gazzettaufficiale.it/eli/gu/2024/12/04/49/s1/pdf" } },
    { source: "ecli-it", query: "ECLI:IT:COST:2024:192", number: "ECLI:IT:COST:2024:192",
        date: "", proof: "official-italy-constitutional-court-rdf", requireHash: true,
        details: { judgmentNumber: "192/2024", documentType: "Sentenza", publicationStatus: "metadata-only" } },
    { source: "ecli-it", query: "ECLI:IT:COST:2026:116", number: "ECLI:IT:COST:2026:116",
        date: "", proof: "official-italy-constitutional-court-rdf", requireHash: true,
        details: { judgmentNumber: "116/2026", documentType: "Sentenza", publicationStatus: "metadata-only" } },
    { source: "ecli-it", query: "ECLI:IT:COST:2026:13 | 2026-02-04 | T-260013", number: "ECLI:IT:COST:2026:13",
        date: "2025-10-21", proof: "official-italy-constitutional-gazette", requireHash: true,
        url: "https://www.gazzettaufficiale.it/eli/id/2026/02/04/T-260013/s1", details: { filedOn: "2026-02-03",
            gazetteIssue: "5", gazettePublishedOn: "2026-02-04" } },
    { source: "sweden-case", query: "55d7d92c-32df-4968-9df3-a346afe239e5", number: "55d7d92c-32df-4968-9df3-a346afe239e5",
        date: "2026-11-19", basis: "B 9212-26", proof: "official-sweden-court-json",
        details: { country: "SE", courtCode: "HDO", publicationStatus: "metadata-only" },
        url: "https://rattspraxis.etjanst.domstol.se/sok/publicering/a36ef543-9e16-442f-970d-1d473d405a27?domstolskod=HDO" },
    { source: "sweden-case", query: "6b4eacc8-aff9-48cd-9403-8434e0b9bae4", number: "6b4eacc8-aff9-48cd-9403-8434e0b9bae4",
        date: "2026-11-30", basis: "1960-26", proof: "official-sweden-court-json",
        details: { country: "SE", courtCode: "HFD", publicationStatus: "metadata-only" },
        url: "https://rattspraxis.etjanst.domstol.se/sok/publicering/559c9cfc-42fd-41e0-98f3-30ab2e296d09?domstolskod=HFD" },
    { source: "ankara-university-thesis", query: "20.500.12575/72813", number: "20.500.12575/72813", date: "",
        kind: "masterThesis", proof: "official-ankara-university-oai-dc", requireHash: true,
        url: "https://hdl.handle.net/20.500.12575/72813",
        details: { publicationYear: "2020", handle: "20.500.12575/72813", rights: "openAccess", publicationStatus: "metadata-only" } },
    { source: "hacettepe-thesis", query: "11655/24961", number: "11655/24961", date: "",
        kind: "masterThesis", proof: "official-hacettepe-oai-dc", requireHash: true,
        url: "https://hdl.handle.net/11655/24961",
        details: { publicationYear: "2021", handle: "11655/24961", rights: "info:eu-repo/semantics/openAccess", publicationStatus: "metadata-only" } },
    { source: "finlex-privacy-decision", query: "2025/2443", number: "2025/2443", basis: "TSV/61/2021", date: "2025-01-15",
        proof: "official-finlex-decision-akoma-ntoso", expectedStatus: "ok", requireHash: true,
        details: { language: "fin", publicationStatus: "metadata-only", license: "CC BY 4.0" } },
    { source: "finlex-treaty", query: "2024/68", number: "2024/68", date: "",
        proof: "official-finlex-treaty-series-akoma-ntoso", requireHash: true,
        details: { publicationDate: "2024-07-08", documentSignedOn: "2024-07-04" } },
    { source: "finlex-treaty", query: "2024/69", number: "2024/69", date: "",
        proof: "official-finlex-treaty-series-akoma-ntoso", requireHash: true,
        details: { publicationDate: "2024-08-30", documentSignedOn: "2024-07-05" } },
    { source: "ecli-fi", query: "ECLI:FI:KKO:2024:65", number: "ECLI:FI:KKO:2024:65", date: "2024-10-31",
        proof: "official-finlex-precedent-html", requireHash: true, details: { courtCode: "KKO", ledgerNumber: "1610" } },
    { source: "ecli-fi", query: "ECLI:FI:KHO:2024:65", number: "ECLI:FI:KHO:2024:65", date: "2024-04-25",
        proof: "official-finlex-precedent-html", requireHash: true, details: { courtCode: "KHO", ledgerNumber: "1187" } },
    { source: "ohchr-juris", query: "3761 | CCPR/C/136/D/3730/2020", number: "3730/2020", basis: "CCPR/C/136/D/3730/2020",
        date: "2022-10-25", proof: "official-ohchr-jurisprudence-record",
        details: { committee: "CCPR", country: "Türkiye", countryCode: "TUR", decisionType: "Decision on merits" } },
    { source: "ohchr-juris", query: "2956 | CRC/C/88/D/108/2019", number: "108/2019", date: "2021-09-22",
        proof: "official-ohchr-jurisprudence-record",
        details: { committee: "CRC", country: "Türkiye", decisionType: "Inadmissibility decision" } },
    { source: "uk-legislation", query: "ukpga/2018/12/section/3 | original", number: "ukpga/2018/12/section/3",
        date: "2018-05-23", proof: "official-uk-legislation-xml", requireHash: true,
        details: { edition: "as-enacted", sectionNumber: "3", textScope: "provision-extract" } },
    { source: "uk-legislation", query: "ukpga/2018/12/section/3 | 2024-01-01", number: "ukpga/2018/12/section/3",
        date: "2024-01-01", proof: "official-uk-legislation-xml", requireHash: true,
        details: { edition: "point-in-time", pointInTime: "2024-01-01", sectionNumber: "3", textScope: "provision-extract" } },
    { source: "eu-legislation-text", query: "32016R0679 | ENG", proof: "cellar-wemi-xhtml-item", requireHash: true,
        details: { edition: "official-journal-publication", textScope: "bounded-excerpt" } },
    { source: "eu-legislation-text", query: "reg/2016/679/2016-05-04 | FRA", proof: "cellar-wemi-xhtml-item", requireHash: true,
        details: { edition: "dated-consolidation", editionDate: "2016-05-04", textScope: "bounded-excerpt" } },
    { source: "ted-notices", query: "pubno:70919-2026 | cpv:72000000 | country:BEL | type:cn-standard",
        filters: { from: "2026-01-30", to: "2026-01-30" }, number: "70919-2026", date: "2026-01-30",
        proof: "ted-public-notice-api", details: { countryOfPerformance: "BEL", noticeType: "cn-standard" } },
    { source: "eu-competition", query: "AT.40547", basis: "AT.40547", date: "2022-11-29",
        details: { decisionType: "settlement", publicationVersion: "non-confidential" } },
    { source: "edpb-register", query: "18-5-5", number: "18-5-5",
        details: { registerDate: "2023-01-12", competentCountry: "IE", publicationVersion: "redacted-public",
            documentUrl: "https://www.edpb.europa.eu/system/files/2023-01/facebook-18-5-5_final_decision_redacted_en.pdf" } },
    { source: "hudoc-exec", query: "28749/18", number: "28749/18", date: "2019-12-10", kind: "echr-execution-case",
        details: { executionStatus: "pending", supervisionProcedure: "enhanced", respondentState: "TUR",
            committeeDocumentStatus: "verified", committeeDocumentReference: "CM/Del/Dec(2026)1574/H46-1",
            committeeDocumentDate: "2026-10-30", committeeDocumentVerified: "true" } },
];
const internationalCases = [
    { source: "mfa-treaties", query: "Lozan", number: "88", records: 10, expectedStatus: "partial",
        proof: "official-turkish-mfa-treaty-index", url: "https://ua.mfa.gov.tr/detay.aspx?88" },
    { source: "mfa-treaties", query: "88", number: "88", date: "", expectedStatus: "ok", requireHash: true,
        proof: "official-turkish-mfa-treaty-record", url: "https://ua.mfa.gov.tr/detay.aspx?88",
        details: { approvalLawNumber: "340", reportedGazetteDate: "23.08.1923", publisherAttachmentCount: "4" } },
    { source: "ilo-tr-ministry", query: "C087", basis: "C087", date: "", proof: "official-turkey-ministry-ilo-in-force-list",
        kind: "treaty-participant-status", details: { publishedStatus: "in-force-as-listed-by-ministry" } },
    { source: "hcch-status", query: "24 | TUR", basis: "24", date: "2000-05-31",
        proof: "official-hcch-country-status", kind: "treaty-participant-status",
        details: { country: "Türkiye", instrumentType: "ratification", countryEntryIntoForce: "2000-08-01",
            globalEntryIntoForce: "1983-12-01", notificationReferences: "Reservations 26" } },
    { source: "un-treaties", query: "IV-11 | TUR", basis: "IV-11", date: "1995-04-04",
        proof: "official-un-depositary-status", details: { country: "Türkiye", instrumentType: "ratification",
            globalEntryIntoForce: "1990-09-02", publishedNoteType: "reservation" } },
    { source: "un-treaties", query: "X-10 | TUR", basis: "X-10", date: "2010-07-07",
        proof: "official-un-depositary-status", details: { instrumentType: "accession", globalEntryIntoForce: "1988-01-01" } },
    { source: "ilo-unts", query: "C087", basis: "C087", date: "1993-07-12", proof: "official-ilo-unts-ratification-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "881", instrumentType: "ratification",
            countryEntryIntoForce: "1994-07-12", recordScope: "historical-registration" } },
    { source: "ilo-unts", query: "C182", basis: "C182", date: "2001-08-02", proof: "official-ilo-unts-ratification-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "37245", instrumentType: "ratification",
            countryEntryIntoForce: "2002-08-02", recordScope: "historical-registration" } },
    { source: "ilo-unts", query: "C058", basis: "C058", date: "1959-09-29", proof: "official-ilo-unts-ratification-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "635", instrumentType: "ratification",
            countryEntryIntoForce: "1960-09-29", recordScope: "historical-registration" } },
    { source: "ilo-unts", query: "C059", basis: "C059", date: "1993-07-12", proof: "official-ilo-unts-ratification-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "636", instrumentType: "ratification",
            countryEntryIntoForce: "1994-07-12", recordScope: "historical-registration" } },
    { source: "ilo-unts", query: "C058 | denunciation", basis: "C058", date: "1998-10-30", proof: "official-ilo-unts-denunciation-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "635", instrumentType: "denunciation",
            countryDenunciationEffectiveOn: "1999-10-30", recordScope: "historical-registration" } },
    { source: "ilo-unts", query: "C059 | denunciation", basis: "C059", date: "1998-10-30", proof: "official-ilo-unts-denunciation-record",
        kind: "treaty-participant-status", details: { countryCode: "TUR", unRegistrationNumber: "636", instrumentType: "denunciation",
            countryDenunciationEffectiveOn: "1999-10-30", recordScope: "historical-registration" } },
    { source: "uncitral-clout", query: "281", number: "281", date: "",
        proof: "official-uncitral-clout-cisg-index", kind: "clout-case-abstract",
        details: { instrument: "CISG", jurisdiction: "Germany", abstractIssue: "26",
            documentUrl: "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/26" } },
    { source: "uncitral-clout", query: "NYC:2341", number: "2341", date: "",
        proof: "official-uncitral-clout-nyc-index", details: { documentUrl: "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/HYB/2341" } },
    { source: "uncitral-clout", query: "MAL:2341", number: "2341", date: "",
        proof: "official-uncitral-clout-mal-index", details: { documentUrl: "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/HYB/2341" } },
    { source: "uncitral-clout", query: "MLCBI:2241", number: "2241", date: "",
        proof: "official-uncitral-clout-mlcbi-index", details: { documentUrl: "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/MLCBI/2241" } },
    { source: "uncitral-clout", query: "MLEC:1241", number: "1241", date: "",
        proof: "official-uncitral-clout-mlec-index", details: { abstractIssue: "129" } },
    { source: "uncitral-clout", query: "MLES:1308", number: "1308", date: "",
        proof: "official-uncitral-clout-mles-index", details: { abstractIssue: "137" } },
    { source: "uncitral-clout", query: "LC:1050", number: "1050", date: "",
        proof: "official-uncitral-clout-lc-index", details: { abstractIssue: "107" } },
    { source: "uncitral-clout", query: "HR:159", number: "159", date: "",
        proof: "official-uncitral-clout-hr-index", details: { abstractIssue: "11" } },
    { source: "uncitral-clout", query: "MLICT:1238", number: "1238", date: "",
        proof: "official-uncitral-clout-mlict-index", details: { abstractIssue: "128" } },
    { source: "uncitral-clout", query: "ECC:1196", number: "1196", date: "",
        proof: "official-uncitral-clout-ecc-index", details: { abstractIssue: "124" } },
    { source: "uncitral-clout", query: "MLETR:2190", number: "2190", date: "",
        proof: "official-uncitral-clout-mletr-index", details: { documentUrl: "https://docs.un.org/A/CN.9/SER.C/ABSTRACTS/HYB/2190" } },
    { source: "uncitral-clout", query: "MML:1847", number: "1847", date: "",
        proof: "official-uncitral-clout-mml-index", details: { abstractIssue: "202" } },
    { source: "uncitral-clout", query: "CIGSLC:1139", number: "1139", date: "",
        proof: "official-uncitral-clout-cigslc-index", details: { abstractIssue: "116", jurisdiction: "Tunisia" } },
    { source: "uncitral-clout", query: "LGIL:211/2011", number: "", basis: "211/2011", date: "2011-07-04",
        proof: "official-uncitral-lgil-native-docket", requireHash: true,
        url: "https://uncitral.un.org/sites/default/files/2026-03/esp_040711_ft.pdf",
        details: { country: "Spain", cloutNumberStatus: "publisher-placeholder", nativeDocket: "211/2011" } },
    { source: "wto-dispute", query: "DS583", number: "DS583", date: "", kind: "wto-dispute-summary",
        proof: "official-wto-dispute-page", details: { consultationsRequestedOn: "2019-04-02" } },
    { source: "wto-dispute", query: "DS583 | 583-13_e.pdf", number: "WT/DS583/ARB25", basis: "DS583",
        date: "2022-07-25", kind: "wto-article-25-award", proof: "official-wto-award-pdf", requireHash: true },
    { source: "icsid-case", query: "ARB/15/31", number: "ARB/15/31", date: "", kind: "icsid-case-record",
        proof: "official-icsid-public-register", details: { registeredOn: "2015-07-30", proceedingStatus: "Concluded" } },
    { source: "icsid-case", query: "ARB/15/31 | award", number: "ARB/15/31", date: "2024-03-08",
        kind: "icsid-published-award", proof: "official-icsid-public-register",
        url: "https://icsidfiles.worldbank.org/icsid/ICSIDBLOBS/OnlineAwards/C4706/DS19558_En.pdf" },
    { source: "wipo-udrp", query: "D2024-0001", number: "D2024-0001", date: "2024-02-19",
        kind: "wipo-udrp-panel-decision", proof: "official-wipo-udrp-pdf", requireHash: true },
    { source: "govinfo-publication", query: "PLAW-118publ50", basis: "PLAW-118publ50", number: "Public Law 118-50",
        date: "2024-04-24", kind: "us-federal-public-law", proof: "official-govinfo-mods", requireHash: true,
        details: { approvalDate: "2024-04-24", relatedBillNumber: "H.R. 815" } },
    { source: "govinfo-publication", query: "BILLS-118hr815ih", basis: "BILLS-118hr815ih", number: "H.R. 815",
        date: "2023-02-02", kind: "us-congressional-bill-version", proof: "official-govinfo-mods", requireHash: true,
        details: { billVersion: "ih" } },
    { source: "govinfo-publication", query: "BILLS-118hr815eas", basis: "BILLS-118hr815eas", number: "H.R. 815",
        date: "2024-02-13", kind: "us-congressional-bill-version", proof: "official-govinfo-mods", requireHash: true,
        details: { billVersion: "eas" } },
    { source: "govinfo-publication", query: "CRPT-118hrpt888", basis: "CRPT-118hrpt888", number: "H. Rept. 118-888",
        date: "2024-12-17", proof: "official-govinfo-mods", kind: "us-congressional-report", requireHash: true,
        details: { chamber: "HOUSE", relatedBillNumber: "H.R. 5840", relatedBillStatusId: "BILLSTATUS-118hr5840" } },
    { source: "govinfo-publication", query: "CRPT-109srpt322", basis: "CRPT-109srpt322", number: "S. Rept. 109-322",
        date: "2005-12-31", proof: "official-govinfo-mods", kind: "us-congressional-report", requireHash: true,
        details: { chamber: "SENATE" } },
    { source: "govinfo-publication", query: "CREC-2024-04-23-pt1-PgS2943-8 | BILLSTATUS-118hr815",
        basis: "CREC-2024-04-23-pt1-PgS2943-8", number: "170 Cong. Rec. S2943", date: "2024-04-23",
        proof: "official-govinfo-congressional-record-mods", kind: "us-congressional-record-granule", requireHash: true,
        details: { chamberSection: "Senate", referencedBillNumber: "H.R. 815", referencedBillStatusId: "BILLSTATUS-118hr815" } },
    { source: "govinfo-publication", query: "PLAW-118publ202", basis: "PLAW-118publ202", number: "Public Law 118-202",
        date: "2024-12-23", proof: "official-govinfo-mods", kind: "us-federal-public-law", requireHash: true,
        details: { approvalDate: "2024-12-23", relatedBillNumber: "S. 3959" } },
    { source: "govinfo-publication", query: "GPO-CONAN-2022", number: "GPO-CONAN-2022",
        date: "2022-06-30", proof: "official-govinfo-constitution-annotated-mods", kind: "us-constitution-annotated", requireHash: true,
        details: { editionType: "edition", senateDocumentCitation: "S. Doc. 117-12" } },
    { source: "govinfo-publication", query: "GPO-CONAN-2026-SUPP", number: "GPO-CONAN-2026-SUPP",
        date: "2026-10-20", proof: "official-govinfo-constitution-annotated-mods", kind: "us-constitution-annotated", requireHash: true,
        details: { editionType: "supplement", senateDocumentCitation: "S. Doc. 119-7" } },
    { source: "govinfo-publication", query: "CDOC-119tdoc2", number: "Treaty Doc. 119-2", basis: "CDOC-119tdoc2",
        date: "2026-09-14", kind: "us-senate-treaty-document", proof: "official-govinfo-mods", requireHash: true,
        details: { chamber: "SENATE", recordScope: "submitted-to-us-senate", publicationDate: "2026-09-14" } },
    { source: "govinfo-publication", query: "CDOC-118tdoc1", number: "Treaty Doc. 118-1", basis: "CDOC-118tdoc1",
        date: "2023-12-18", kind: "us-senate-treaty-document", proof: "official-govinfo-mods", requireHash: true,
        details: { chamber: "SENATE", recordScope: "submitted-to-us-senate", publicationDate: "2023-12-18" } },
    { source: "govinfo-bill-status", query: "BILLSTATUS-118hr815", basis: "BILLSTATUS-118hr815", number: "H.R. 815",
        date: "2024-04-24", kind: "us-congressional-bill-status", proof: "official-govinfo-bill-status-xml", requireHash: true,
        details: { introducedDate: "2023-02-02", latestActionDate: "2024-04-24", relatedPublicLawNumber: "118-50",
            recentActions: /^2024-04-24 .*118-50[^\n]*\n2024-04-2[34] .+/ } },
];
const extendedCatalogueCases = [
    { source: "judicial-assistance", query: "69/2 EK-6", basis: "69/2 EK-6",
        kind: "judicial-assistance-annex", details: { evidenceSha256: /^[a-f0-9]{64}$/ } },
    { source: "judicial-assistance", query: "69/2 EK-99", records: 0, expectedStatus: "no-results" },
    { source: "work-permit-criteria", query: "1. Bilişim sektörü / 1.1", basis: "1. Bilişim sektörü / 1.1",
        kind: "work-permit-criterion", requireHash: true },
    { source: "work-permit-criteria", query: "1. Bilişim sektörü / 1.99", records: 0, expectedStatus: "no-results" },
    { source: "work-permit-criteria", query: "4. İstihdam ve mali yeterlilik kriteri istisnası / 4.1",
        filters: { from: "2026-08-03", to: "2026-08-03" }, date: "2026-08-03",
        kind: "work-permit-criterion", details: { dateMeaning: "explicit-effective-date" } },
    { source: "migration-publications", query: "2014/6883", basis: "2014/6883", date: "2014-10-22",
        kind: "original-gazette-regulation", requireHash: true, details: { dateMeaning: "gazette-publication-date" } },
    { source: "migration-publications", query: "2014/6883", filters: { to: "2014-10-21" },
        records: 0, expectedStatus: "page-filter-empty" },
    { source: "customs-circulars", query: "2026/7", filters: { from: "2026-02-27", to: "2026-02-27" },
        basis: "2026/7", date: "2026-02-27", kind: "customs-circular", details: { evidenceSha256: /^[a-f0-9]{64}$/ } },
    { source: "customs-circulars", query: "2026/7", filters: { to: "2026-02-26" },
        records: 0, expectedStatus: "page-filter-empty" },
    { source: "customs-circulars", query: "2026/11", basis: "2026/11", date: "",
        kind: "customs-circular", details: { dateMeaning: "unverified-circular-date" } },
    { source: "customs-circulars", query: "*", page: 2, basis: "2026/12",
        kind: "customs-circular", hasMore: false, details: { evidenceSha256: /^[a-f0-9]{64}$/ } },
    { source: "kik-decisions", query: "edevlet: 2026/UM.IV-2866", number: "2026/UM.IV-2866", date: "2026-11-18",
        url: "https://www.turkiye.gov.tr/kik-kurul-karar-sorgula", requireHash: true,
        details: { publisherRoute: "e-devlet", idareAdi: "BELEN BELEDİYE BAŞKANLIĞI FEN İŞLERİ MÜDÜRLÜĞÜ" } },
    { source: "tihek", query: "pdf:2025/124 | e8sgoe.pdf", number: "2025/124", date: "2025-03-12",
        kind: "equality-decision", proof: verified, allowCooldown: true,
        url: "https://www.tihek.gov.tr/public/images/kararlar/e8sgoe.pdf" },
    { source: "kocaeli-sale-archive", query: "Kocaeli 1 | 2025/26 | 2026-02-17", page: 10, number: "2025/26", date: "",
        proof: "official-kocaeli-csb-archive-index", kind: "historical-auction-notice",
        url: "https://webdosya.csb.gov.tr/v2/kocaeli/2026/02/EK-1_-3-17-02-2026-20260218095758.pdf",
        details: { publicationDate: "2026-02-17", publicationStatus: "metadata-only" } },
    { source: "kocaeli-sale-archive", query: "Körfez | 2026/31 | 2026-11-27", number: "2026/31", date: "",
        proof: "official-kocaeli-csb-archive-index", kind: "historical-auction-notice",
        url: "https://webdosya.csb.gov.tr/v2/kocaeli/2026/11/Untitled_11262026_013743-20261130085313.pdf",
        details: { publicationDate: "2026-11-27", publicationStatus: "metadata-only" } },
    { source: "inebolu-sale-archive", query: "2022 | 2022/29", number: "2022/29", date: "",
        proof: "official-courthouse-archive-index", kind: "historical-auction-notice", expectedStatus: "ok",
        url: "https://rayp.adalet.gov.tr/resimler/157/dosya/2022-29-satis08-08-202211-24-am.pdf",
        details: { propertyKind: "immovable", publicationDate: "2022-08-08" } },
    { source: "meb-direct-procurement", query: "26DT1643852", number: "26DT1643852", date: "",
        kind: "direct-procurement-notice", proof: "official-meb-direct-procurement-identity", expectedStatus: "ok",
        details: { noticeType: "announcement", publicationDate: "2026-08-28", submissionDeadlineLocal: "2026-08-31T09:00" } },
    { source: "meb-direct-procurement", query: "22DT1219825", number: "22DT1219825", date: "2022-11-18",
        kind: "direct-procurement-notice", proof: "official-meb-direct-procurement-identity", expectedStatus: "ok",
        details: { noticeType: "result-announcement", publicationDate: "2022-11-23" } },
    { source: "ysk", query: "2026/109 | 2026-03-03", number: "2026/109", date: "2026-02-27", kind: "election-board-decision",
        proof: "ysk-official-gazette-index", details: { gazetteIssue: "33185", gazettePublishedOn: "2026-03-03" } },
    { source: "ysk", query: "yayım: 2023-03-10", filters: { supplement: 2 }, number: "2023/90", records: 2, date: "2023-03-10",
        kind: "election-board-decision", proof: "ysk-official-gazette-index",
        url: "https://www.resmigazete.gov.tr/eskiler/2023/03/20230310M2-1.pdf",
        details: { gazetteIssue: "32128", gazettePublishedOn: "2023-03-10", gazetteSupplement: "2", indexSha256: /^[a-f0-9]{64}$/ } },
    { source: "ysk", query: "2023/224 | 2023-03-24", number: "2023/224", date: "2023-03-23",
        kind: "election-board-decision", proof: "ysk-official-gazette-index",
        url: "https://www.resmigazete.gov.tr/eskiler/2023/03/20230324-12.pdf",
        details: { gazetteIssue: "32142", gazettePublishedOn: "2023-03-24", annexIncluded: "true" } },
    { source: "ysk", query: "yayım: 2023-03-12", number: "2023/92", records: 5, date: "2023-03-11",
        kind: "election-board-decision", proof: "ysk-official-gazette-index",
        url: "https://www.resmigazete.gov.tr/eskiler/2023/03/20230312-9.pdf",
        details: { gazetteIssue: "32130", gazettePublishedOn: "2023-03-12" } },
    { source: "ysk", query: "2026/109 | belge:58015403", number: "2026/109", date: "2026-02-27", kind: "election-board-decision",
        proof: verified, details: { documentId: "58015403" } },
    { source: "ekap-tender-detail",
        query: "2026/2217854 | 008d91f494e0bfcc1fb51d3b5d10fa966bdf5377caab513510673017ccbbf2a4 | 5bcc6584048a6fe0d5e7e8f539884f001022df145ed0b0d455ec399eea5f7999",
        basis: "2026/2217854", date: "", proof: "official-legacy-tender-identity",
        details: { province: "SAMSUN", okas: "60170000", tenderApprovalDate: "2026-11-12", initialNoticeDates: "2026-11-18" } },
    { source: "iskur", query: "arsiv:2024/1", number: "2024/1", date: "", kind: "circular",
        proof: verified, requireHash: true, url: "https://www.iskur.gov.tr/medya/zeobqn2x/yururlukten-kaldirilan-mevzuat-2.zip",
        details: { pageCount: "140", versionAsOf: "2024-01-22", versionApprovalNumber: "15354006" } },
    { source: "danistay-bulletin", query: "2025-10/11", kind: "danistay-decision-bulletin",
        proof: "official-bulletin-cover", requireHash: true,
        details: { bulletinNumber: "11", publicationMonth: "2025-10" } },
    { source: "danistay-bulletin", query: "1965-2024", kind: "danistay-ictihadi-birlestirme-bulletin",
        proof: "official-bulletin-cover", requireHash: true,
        details: { coverageStartYear: "1965", coverageEndYear: "2024", publicationMonth: "2021-02", editionUpdatedOn: "2025-10-09" } },
    { source: "aym-norm-notice", query: "2025/156", basis: "2025/156", number: "2026/131", date: "2026-06-04",
        kind: "aym-norm-press-notice", proof: "official-press-notice", requireHash: true,
        details: { publicationDate: "2026-09-30", noticeNumber: "ND 21/26",
            fullDecisionEvidence: "official-decision-identity-matched" } },
    { source: "sgk", query: "dizin:2022/14", number: "2022/14", date: "", kind: "circular",
        proof: index, url: "https://kms.kaysis.gov.tr/Home/Goster/190673" },
    { source: "turkpatent", query: "cografi-isaret:112", number: "112", date: "2021-11-01",
        kind: "official-bulletin", proof: verified, url: "https://webim.turkpatent.gov.tr/file/44cbc420-0250-4665-87a1-204b8bf5afab" },
    { source: "turkpatent", query: "marka:505", number: "505", date: "2026-11-27",
        kind: "official-bulletin", proof: index, details: { series: "marka" } },
    { source: "turkpatent", query: "tasarim:497", number: "497", date: "2026-11-24",
        kind: "official-bulletin", proof: index, details: { series: "tasarim" } },
    { source: "turkpatent", query: "tebligat:21", number: "21", date: "2026-11-05",
        kind: "official-bulletin", proof: index, details: { series: "tebligat" } },
];
const referenceCases = [
    { source: "mediation-tariff", query: "2026", date: "2025-12-26", details: { officialIdentifier: "2026", gazetteIssue: "33119" } },
    { source: "expert-tariff", query: "2026", filters: { effectiveOn: "2026-01-01" }, details: { effectiveOn: "2026-01-01", gazetteIssue: "33119" } },
    { source: "expert-tariff", query: "2026", filters: { effectiveOn: "2025-12-31" }, records: 0, expectedStatus: "no-results" },
    { source: "conciliation-tariff", query: "2026", details: { effectiveOn: "2026-01-01" } },
    { source: "consumer-threshold", query: "2026", details: { thresholdTry: "186000", comparison: "strictly-below", gazetteIssue: "33116" } },
    { source: "land-registry-circulars", query: "2025/8", details: { officialIdentifier: "2017/2+2025/8" } },
    { source: "forensic-medicine-guides", query: "yaralama-kilavuzu", details: { officialIdentifier: "yaralama-kilavuzu" } },
    { source: "eu-transposition", query: "32019L1937", manualUrl: "https://eur-lex.europa.eu/legal-content/EN/NIM/?uri=CELEX:32019L1937" },
    { source: "canada-federal-law", query: "A-1", details: { officialIdentifier: "A-1" } },
    { source: "us-ecfr", query: "1 1", filters: { effectiveOn: "2025-01-01" }, details: { versionDate: "2025-01-01" } },
    { source: "us-ecfr", query: "1 1", filters: { effectiveOn: "2024-01-01" }, details: { versionDate: "2024-01-01" } },
].map(sample => ({ ...sample, proof: "official-reference-publication", requireHash: true }));
const selectedCases = requested.length
    ? [...cases, ...regulatoryCases, ...civicAndIndustryCases, ...europeanCases, ...internationalCases, ...extendedCatalogueCases, ...referenceCases]
        .filter(sample => requested.includes(sample.source) || requested.includes(`${sample.source}=${sample.query}`))
    : cases;
assert.ok(selectedCases.length, "At least one known source is required.");

const inputs = selectedCases.map(({ source, query, page, filters }) =>
    ({ source, query, ...(page ? { page } : {}), ...(filters ? { filters } : {}) }));
const approvals = inputs.flatMap((input, index) => selectedCases[index].noApproval ? [] :
    ["--approve-search", JSON.stringify(input)]);
assert.ok(approvals.length / 2 <= 16, "Select a smaller group of sources for one approval session.");
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory), ...approvals],
    { stdio: ["pipe", "pipe", "inherit"] });
const exit = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const watchdog = setTimeout(() => server.kill(), 240_000);
let messageId = 0;

async function request(method, params) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", id: ++messageId, method, params }) + "\n");
    const line = await lines.next();
    assert.equal(line.done, false, "MCP process ended before replying.");
    const response = JSON.parse(line.value);
    assert.equal(response.id, messageId);
    assert.ok(response.result, line.value);
    return response.result;
}

async function search(input) {
    const response = await request("tools/call", { name: "public_search", arguments: input });
    return { data: JSON.parse(response.content[0].text), error: response.isError === true };
}

function verify(sample, response) {
    const { data, error } = response;
    if (sample.allowCooldown && error && data.code === "rate-limited") {
        assert.ok(Date.parse(data.retryAt) > Date.now());
        assert.equal(new URL(data.guidance.sourceUrl).hostname, "www.tihek.gov.tr");
        return { status: data.code, retryAt: data.retryAt, url: data.guidance.sourceUrl };
    }
    if (sample.manualUrl) {
        assert.equal(error, true);
        assert.equal(data.code, "manual-source");
        assert.equal(data.guidance.sourceUrl, sample.manualUrl);
        return { status: data.code, url: data.guidance.sourceUrl };
    }

    assert.equal(error, false, `Unexpected MCP error: ${data.code}`);
    if (sample.hasMore !== undefined) assert.equal(data.hasMore, sample.hasMore);
    assert.equal(data.sources.length, sample.records ?? 1, `Unexpected record count; status ${data.status}`);
    if (sample.records === 0) {
        assert.equal(data.status, sample.expectedStatus);
        assert.equal(data.total, 0);
        assert.equal(data.hasMore, false);
        return { status: data.status, total: data.total };
    }
    const record = sample.records ? data.sources.find(item => item.kararNo === sample.number) : data.sources[0];
    assert.ok(record, "Expected record missing from the result set.");
    if (sample.kind) assert.equal(record.details.documentKind ?? record.details.documentType, sample.kind);
    if (sample.number !== undefined) assert.equal(record.kararNo, sample.number);
    if (sample.date !== undefined) assert.equal(record.decisionDate, sample.date);
    if (sample.basis !== undefined) assert.equal(record.esasNo, sample.basis);
    if (sample.url) assert.equal(record.url, sample.url);
    if (sample.proof) assert.equal(record.details.proof, sample.proof);
    if (sample.expectedStatus || sample.proof === linked) assert.equal(data.status, sample.expectedStatus ?? "partial");
    if (sample.requireHash || [linked, verified, "official-revision-conflict"].includes(sample.proof) || sample.details?.gazetteProof === verified)
        assert.match(record.sha256, /^[a-f0-9]{64}$/);
    if (sample.details) {
        for (const [key, value] of Object.entries(sample.details)) {
            if (value instanceof RegExp) assert.match(record.details[key], value);
            else assert.equal(record.details[key], value);
        }
    }
    return { status: data.status, number: record.kararNo, date: record.decisionDate,
        proof: record.details.proof ?? record.details.gazetteProof,
        url: record.url, sha256: record.sha256 };
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "publications-live-check", version: "1" } });
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", method: "notifications/initialized" }) + "\n");
    let failures = 0;
    const pacing = livePacer();
    for (const [position, sample] of selectedCases.entries()) {
        const destinations = publicationDestinations(sample);
        await pacing.before(destinations);
        const response = await search(inputs[position]);
        pacing.after(destinations);
        try {
            const outcome = verify(sample, response);
            console.log(JSON.stringify({ source: sample.source, query: sample.query, ...outcome }));
        } catch (error) {
            failures++;
            console.error(JSON.stringify({ source: sample.source, query: sample.query, error: error.message,
                status: response.data.code ?? response.data.status, message: response.data.message, returned: response.data.sources?.length }));
        }
    }
    const thesisPosition = selectedCases.findIndex(sample =>
        sample.source === "yok-thesis" && sample.number === sample.query && !sample.manualUrl);
    if (thesisPosition >= 0 && failures === 0) {
        const result = await request("tools/call", { name: "public_search_batch",
            arguments: { searches: [{ source: "uyap-esatis", query: "Ankara taşınmaz" }, inputs[thesisPosition]] } });
        assert.notEqual(result.isError, true);
        const value = JSON.parse(result.content[0].text);
        assert.equal(value.status, "partial");
        assert.deepEqual(value.runs.map(run => run.status), ["manual-source", "ok"]);
        assert.equal(value.runs[0].guidance.instructions.relatedLinks[0].url, "https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP");
        assert.equal(value.runs[1].cached, true);
        assert.equal(value.cards.length, 1);
        console.log("National sources OK · e-Satış browser guidance plus cached YÖK record in the same MCP batch");
    }
    server.stdin.end();
    assert.equal((await exit)[0], 0);
    assert.equal(failures, 0);
} finally {
    clearTimeout(watchdog);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}

function publicationDestinations(sample) {
    if (sample.noApproval || sample.manualUrl || sample.source === "eu-competition-data") return [];
    const referenceHost = {
        "mediation-tariff": "adb.adalet.gov.tr", "expert-tariff": "bilirkisilik.adalet.gov.tr",
        "conciliation-tariff": "alternatifcozumler.adalet.gov.tr", "consumer-threshold": "tuketici.ticaret.gov.tr",
        "land-registry-circulars": "www.tkgm.gov.tr", "forensic-medicine-guides": "www.atk.gov.tr",
        "canada-federal-law": "laws-lois.justice.gc.ca", "us-ecfr": "www.ecfr.gov",
    }[sample.source];
    if (referenceHost) return [referenceHost];
    if (sample.source === "kik-decisions" && sample.query.startsWith("edevlet:")) return ["www.turkiye.gov.tr"];
    if (sample.source === "tihek") return ["www.tihek.gov.tr"];
    if (sample.source === "judicial-assistance") return ["diabgm.adalet.gov.tr"];
    if (sample.source === "work-permit-criteria") return ["www.csgb.gov.tr"];
    if (sample.source === "migration-publications") return ["www.resmigazete.gov.tr"];
    if (sample.source === "customs-circulars") return ["koop.ticaret.gov.tr"];
    if (sample.source === "ysk") {
        const gazette = sample.query.startsWith("yayım:") || sample.query.includes("|") && !sample.query.includes("belge:");
        return [gazette
            ? (sample.filters?.supplement ? "resmigazete.gov.tr" : "www.resmigazete.gov.tr")
            : "www.ysk.gov.tr"];
    }
    if (sample.source === "govinfo-bill-status" || sample.source === "govinfo-publication") return ["www.govinfo.gov"];
    if (sample.source === "un-treaties" || sample.source === "ilo-unts") return ["treaties.un.org"];
    if (sample.source === "mfa-treaties") return ["ua.mfa.gov.tr"];
    if (sample.source === "finlex-privacy-decision" || sample.source === "finlex-treaty") return ["opendata.finlex.fi"];
    if (sample.source === "ecli-fi") return ["www.finlex.fi"];
    if (sample.source === "ecli-it") return [sample.query.includes("|") ? "www.gazzettaufficiale.it" : "dati.cortecostituzionale.it"];
    if (sample.source === "uncitral-clout") return ["uncitral.un.org"];
    if (sample.source === "sweden-case") return ["rattspraxis.etjanst.domstol.se"];
    if (sample.source === "ankara-university-thesis") return ["dspace.ankara.edu.tr"];
    if (sample.source === "hacettepe-thesis") return ["openaccess.hacettepe.edu.tr"];
    if (sample.source === "yok-thesis") return ["tez.yok.gov.tr"];
    if (sample.source === "kocaeli-sale-archive") return ["kocaeli.csb.gov.tr"];
    if (sample.source === "ilo-tr-ministry") return ["www.csgb.gov.tr"];
    if (sample.source === "trade-remedy" || sample.source === "trade-safeguard") return ["ticaret.gov.tr"];
    return [sample.source];
}
