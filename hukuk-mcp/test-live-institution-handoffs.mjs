import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory,
    "Usage: node test-live-institution-handoffs.mjs ASSEMBLY STATE_DIRECTORY [--plan-only|kvkk|competition|eurlex|infocuria|hudoc|mixed|spk ...]");
const planOnly = selected.length === 1 && selected[0] === "--plan-only";
const celex = "32016R0679";
const ecli = "ECLI:EU:C:2020:559";
const application = "43835/11 ENG";
const hudocItem = "001-145466";
const publicationsHost = "publications.europa.eu";
const hudocHost = "hudoc.echr.coe.int";
const agencySamples = [
    { name: "kvkk", source: "kvkk-decisions", host: "www.kvkk.gov.tr", identifier: "7595/2022-1358",
        number: "2022/1358", date: "2022-12-23", coverage: "summary" },
    { name: "competition", source: "competition-decisions", host: "www.rekabet.gov.tr", identifier: "86b560e4-d81c-405e-aedb-e61ce96b40f1",
        number: "24-27/653-272", date: "2024-06-27", coverage: "decision-pdf-preview" },
].map(sample => ({
    ...sample, search: { source: sample.source, query: sample.number, page: 1, filters: { from: sample.date, to: sample.date } },
    preview: { source: sample.name, identifier: sample.identifier },
}));
const textSearch = { source: "eu-legislation-text", query: celex + " | ENG", page: 1, filters: {} };
const mixedSearches = [
    { source: "spk-ilke", query: "i-SPK 128.31.a", page: 1, filters: { from: "2026-08-31", to: "2026-08-31" } },
    { source: "sgk", query: "genelge:2022/14", page: 1, filters: { from: "2022-07-07", to: "2022-07-07" } },
    { source: "un-treaties", query: "IV-11 | TUR", page: 1, filters: {} },
    { source: "iskur", query: "genelge:aktif işgücü", page: 1, filters: {} },
];
const sgkArchive = { source: "sgk", query: "2013/9", page: 1, filters: {} };
const spkBulletin = { source: "spk", query: "2026/55", page: 1, filters: {} };
const args = [];
const enabled = name => selected.length === 0 || selected.includes(name);
const approve = (flag, value) => args.push(flag, JSON.stringify(value));
const approveOfficial = (source, identifier) => approve("--approve-official", { source, identifier });
for (const sample of agencySamples.filter(item => enabled(item.name))) {
    approve("--approve-search", sample.search);
    approveOfficial(sample.name, sample.identifier);
}
if (enabled("eurlex")) {
    approveOfficial("eurlex", celex);
    approve("--approve-search", textSearch);
}
if (enabled("infocuria")) approveOfficial("infocuria", ecli);
if (enabled("hudoc")) {
    approveOfficial("hudoc-metadata", application);
    approveOfficial("hudoc", hudocItem);
}
if (enabled("mixed")) {
    approve("--approve-search-batch", { searches: mixedSearches });
    approve("--approve-search", sgkArchive);
}
if (enabled("spk")) {
    if (!enabled("mixed")) approve("--approve-search", mixedSearches[0]);
    approve("--approve-search", spkBulletin);
    approve("--approve-search", { ...spkBulletin, page: 2 });
}
assert.ok(args.length || planOnly, "No cases selected.");

const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory), ...args],
    { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 165_000);
const pacing = livePacer();
let id = 0;

const send = fields => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...fields }) + "\n");

async function request(method, params) {
    send({ id: ++id, method, params });
    const next = await output.next();
    assert.equal(next.done, false);
    const response = JSON.parse(next.value);
    assert.equal(response.id, id);
    assert.ok(response.result, JSON.stringify(response.error));
    return response.result;
}

async function call(name, arguments_, hosts = [], expectedError) {
    await pacing.before(hosts);
    try {
        const response = await request("tools/call", { name, arguments: arguments_ });
        const data = JSON.parse(response.content[0].text);
        if (expectedError) {
            assert.equal(response.isError, true);
            assert.equal(data.code, expectedError);
        } else if (response.isError) {
            throw new Error(JSON.stringify({ tool: name, code: data.code, retryAt: data.retryAt }));
        }
        if (response.structuredContent) assert.deepEqual(response.structuredContent, data);
        return data;
    } finally {
        pacing.after(hosts);
    }
}

async function agency(sample) {
    const result = await call("public_search", sample.search, [sample.host]);
    const [record] = result.sources;
    assert.equal(result.sources.length, 1);
    assert.equal(record.kararNo, sample.number);
    assert.deepEqual(record.nextAction, { tool: "public_official_preview", arguments: sample.preview,
        coverage: sample.coverage, approvalFlag: "--approve-official", approvalArguments: sample.preview });
    if (sample.name === "kvkk") {
        await call(record.nextAction.tool, { ...sample.preview, identifier: "7596/2022-1358" }, [], "needs-review");
    }
    const preview = await call(record.nextAction.tool, record.nextAction.arguments, [sample.host]);
    assert.equal(preview.document.number, sample.number);
    assert.equal(preview.document.date, sample.date);
    assert.equal(preview.document.coverage, sample.coverage);
    assert.ok(preview.document.preview.length > 0);
    console.log(JSON.stringify({ scenario: sample.name, identity: preview.document.number, date: preview.document.date,
        coverage: preview.document.coverage, previewCharacters: preview.document.preview.length, officialUrl: record.url }));
}

function isDigest(value) {
    assert.match(value, /^[0-9a-f]{64}$/);
}

async function plan(input, source) {
    const response = await call("public_source_list", input);
    assert.equal(response.networkRequested, false);
    assert.deepEqual(response.candidates.map(candidate => candidate.source), [source]);
    return response.candidates[0];
}

async function planning() {
    const spkDay = "2026-08-31";
    const spk = await plan({ query: "SPK i-SPK 128.31.a", from: spkDay, to: spkDay }, "spk-ilke");
    assert.deepEqual(spk.nextArguments, mixedSearches[0]);
    assert.equal(spk.capabilities.dateFilters.scope, "selected-catalog");
    assert.deepEqual((await plan({ query: "SPK 128.31.a" }, "spk-ilke")).nextArguments,
        { ...mixedSearches[0], filters: {} });
    assert.deepEqual((await plan({ query: "SPK Bülteni 2026/55" }, "spk")).nextArguments, spkBulletin);
    const sgkDay = "2022-07-07";
    const sgk = await plan({ query: "SGK genelge 2022/14", from: sgkDay, to: sgkDay }, "sgk");
    assert.deepEqual(sgk.nextArguments, mixedSearches[1]);
    assert.equal(sgk.capabilities.dateFilters.scope, "selected-catalog");
    const sgkDirectory = await plan({ query: "SGK dizin:2022/14", from: sgkDay }, "sgk");
    assert.equal(sgkDirectory.nextArguments, null);
    assert.equal(sgkDirectory.capabilities.dateFilters.scope, "not-supported");
    const un = await plan({ query: "BM Antlaşması IV-11 | TUR" }, "un-treaties");
    assert.deepEqual(un.nextArguments, mixedSearches[2]);
    assert.equal(un.capabilities.pagination.mode, "single-page");
    assert.equal((await plan({ query: "BM Antlaşması VI-345 | TUR" }, "un-treaties")).nextArguments, null);
    const european = await plan({ query: celex }, "eurlex");
    assert.deepEqual(european.nextAction.approvalArguments, { source: "eurlex", identifier: celex });
    assert.deepEqual(european.nextArguments, european.nextAction.arguments);
    assert.equal((await plan({ query: celex, from: "2016-01-01" }, "eurlex")).nextAction, undefined);
    console.log("Institutional source plans OK · SPK dates scoped · SGK selected query · supported UN locator · metadata approval");
    return [spk.nextArguments, sgk.nextArguments, un.nextArguments];
}

async function eurlex() {
    const metadata = await call("public_eu_legislation_metadata", { identifier: celex }, [publicationsHost]);
    assert.equal(metadata.document.number, celex);
    assert.equal(metadata.document.coverage, "cellar-metadata-only");
    assert.deepEqual(metadata.document.nextAction, { tool: "public_search", arguments: textSearch,
        coverage: "official-text-extraction", approvalFlag: "--approve-search", approvalArguments: textSearch });
    assert.equal(metadata.document.citationVerifyArguments.claims[0].sha256, metadata.sha256);
    const citation = await call("public_citation_verify", metadata.document.citationVerifyArguments);
    assert.equal(citation.checks[0].status, "verified");
    assert.equal(citation.checks[0].evidence.hashScope, "metadata-response");

    const legislation = await call(metadata.document.nextAction.tool, metadata.document.nextAction.arguments, [publicationsHost]);
    const [record] = legislation.sources;
    assert.equal(record.kararNo, celex);
    assert.equal(record.details.language, "ENG");
    assert.ok(record.text.length > 0);
    isDigest(record.sha256);
    assert.equal(record.nextAction.tool, "public_citation_verify");
    assert.equal(record.nextAction.coverage, "metadata");
    assert.equal(record.nextAction.arguments.claims[0].sha256, undefined);
    const fromText = await call(record.nextAction.tool, record.nextAction.arguments);
    assert.equal(fromText.checks[0].status, "verified");
    assert.equal(fromText.checks[0].evidence.sha256, metadata.sha256);
    console.log(JSON.stringify({ scenario: "eurlex", celex, originalTextCharacters: record.text.length,
        textScope: record.details.textScope, verified: fromText.checks[0].status, hashScope: fromText.checks[0].evidence.hashScope,
        officialUrl: metadata.document.sourceUrl }));
}

async function infocuria() {
    const metadata = await call("public_court_metadata", { source: "infocuria", identifier: ecli }, [publicationsHost]);
    const record = [metadata.document, ...(metadata.relatedDocuments ?? [])].find(item => item.kind === "eu-judgment");
    assert.equal(record.ecli, ecli);
    assert.equal(record.citationVerifyArguments.claims[0].sha256, metadata.sha256);
    const result = await call("public_citation_verify", record.citationVerifyArguments);
    assert.equal(result.checks[0].status, "verified");
    assert.equal(result.checks[0].evidence.ecli, ecli);
    assert.equal(result.checks[0].evidence.hashScope, "metadata-response");
    console.log(JSON.stringify({ scenario: "infocuria", identity: ecli, decision: record.number, date: record.date,
        coverage: record.coverage, verified: result.checks[0].status, officialUrl: record.sourceUrl }));
}

async function hudoc() {
    const metadata = await call("public_court_metadata", { source: "hudoc-metadata", identifier: application }, [hudocHost]);
    const records = [metadata.document, ...(metadata.relatedDocuments ?? [])];
    assert.ok(records.every(item => !item.citationVerifyArguments));
    assert.ok(records.filter(item => item.kind === "hudoc-summary").every(item => !item.nextAction));
    const record = records.find(item => item.nextAction?.arguments?.identifier === hudocItem);
    if (!record) {
        console.log(JSON.stringify({ scenario: "hudoc", identity: application, coverage: "metadata",
            note: "Official feed did not return the tested PDF identity", publishedKinds: records.map(item => item.kind) }));
        return;
    }
    assert.equal(record.nextAction.coverage, "original-or-translation-unverified");
    const preview = await call(record.nextAction.tool, record.nextAction.arguments, [hudocHost]);
    assert.equal(preview.document.number, application.split(" ")[0]);
    assert.equal(preview.document.coverage, record.nextAction.coverage);
    assert.ok(preview.document.preview.length > 0);
    console.log(JSON.stringify({ scenario: "hudoc", identity: hudocItem, number: preview.document.number, date: preview.document.date,
        coverage: preview.document.coverage, previewCharacters: preview.document.preview.length, officialUrl: record.sourceUrl }));
}

async function mixed(planned) {
    const response = await call("public_search_batch", { searches: [...planned, mixedSearches[3]] },
        ["mevzuat.spk.gov.tr", "www.sgk.gov.tr", "treaties.un.org", "www.iskur.gov.tr"]);
    console.log(JSON.stringify({ scenario: "mixed", statuses: response.runs.map(({ source, status }) => [source, status]),
        results: response.cards.map(({ document }) => ({ source: document.source, kind: document.details.documentKind ?? document.details.documentType,
            proof: document.details.proof, coverageReason: document.details.attachmentVerification, url: document.url })) }));
    const cards = new Map(response.cards.map(({ document }) => [document.source, document]));
    assert.equal(cards.get("spk-ilke")?.details.bulletinNumber, "2026/55");
    assert.equal(cards.get("sgk")?.details.documentType, "circular");
    const sgk = cards.get("sgk");
    isDigest(sgk.sha256);
    if (sgk.details.proof !== "official-document-verified") {
        assert.equal(sgk.details.proof, "official-index-linked-document");
        assert.ok(["no-header-text", "header-identity-incomplete"].includes(sgk.details.attachmentVerification));
    }
    assert.equal(cards.get("iskur")?.details.documentType, "circular");
    assert.equal(cards.get("iskur")?.details.proof, "official-document-verified");
    assert.equal(cards.get("un-treaties")?.details.proof, "official-un-depositary-status");
    assert.equal(cards.get("un-treaties")?.details.country, "Türkiye");
    assert.equal(cards.get("un-treaties").nextAction, undefined);
}

async function sgkAlternative() {
    const response = await call("public_search", sgkArchive, ["sgk.gov.tr"]);
    const record = response.sources[0];
    assert.equal(record.kararNo, "2013/9");
    assert.equal(record.details.documentType, "circular");
    console.log(JSON.stringify({ scenario: "sgk-archive", status: response.status, number: record.kararNo, date: record.decisionDate,
        proof: record.details.proof, coverageReason: record.details.attachmentVerification, officialUrl: record.url }));
}

async function spkHistory() {
    const planResult = await plan({ query: "SPK i-SPK 128.31.a", from: "2026-08-31", to: "2026-08-31" }, "spk-ilke");
    const principle = await call(planResult.nextTool, planResult.nextArguments, ["mevzuat.spk.gov.tr"]);
    const [record] = principle.sources;
    assert.equal(record.details.proof, "official-document-verified");
    assert.deepEqual(record.nextAction, { tool: "public_search", arguments: spkBulletin,
        coverage: "official-bulletin-index", approvalFlag: "--approve-search", approvalArguments: spkBulletin });
    const first = await call(record.nextAction.tool, record.nextAction.arguments, ["spk.gov.tr"]);
    assert.equal(first.sources.length, 0);
    assert.equal(first.total, null);
    assert.equal(first.hasMore, true);
    assert.deepEqual(first.nextSearchArguments, { ...spkBulletin, page: 2 });
    await call(record.nextAction.tool, { ...first.nextSearchArguments, page: 3 }, [], "needs-review");
    const second = await call(record.nextAction.tool, first.nextSearchArguments, ["spk.gov.tr"]);
    const [issue] = second.sources;
    assert.equal(issue.details.issueNumber, spkBulletin.query);
    assert.equal(issue.details.publicationDate, "2026-08-31");
    assert.equal(second.hasMore, false);
    isDigest(issue.sha256);
    console.log(JSON.stringify({ scenario: "spk-bulletin", principle: record.kararNo, issue: issue.details.issueNumber,
        date: issue.details.publicationDate, archivePage: 2, pdfPages: issue.details.pdfPages, officialUrl: issue.url }));
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "institution-handoff-check", version: "1" } });
    send({ method: "notifications/initialized" });
    const planned = planOnly || enabled("mixed") ? await planning() : null;
    for (const [name, verify] of [...agencySamples.map(sample => [sample.name, () => agency(sample)]),
        ["eurlex", eurlex], ["infocuria", infocuria], ["hudoc", hudoc], ["mixed", () => mixed(planned)],
        ["mixed", sgkAlternative], ["spk", spkHistory]]) {
        if (!enabled(name)) continue;
        try {
            await verify();
        } catch (error) {
            console.error(JSON.stringify({ scenario: name, error: error.message }));
            process.exitCode = 1;
        }
    }
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
