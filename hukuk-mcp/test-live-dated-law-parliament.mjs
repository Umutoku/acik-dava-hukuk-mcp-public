import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory, mode] = process.argv;
assert.ok(assembly && stateDirectory && (!mode || mode === "--extended"),
    "Usage: node test-live-dated-law-parliament.mjs ASSEMBLY STATE_DIRECTORY [--extended]");

const historySource = "mevzuat-surum";
const statute = "6100 madde 43";
const naturalStatute = "6100 sayılı Kanun’un 43. maddesinin 2. fıkrası";
const docket = "2/2239";
const billId = "cc07c843-0c29-4bf5-9187-019054a60bee";
const before = { source: historySource, query: statute, page: 1, filters: { effectiveOn: "2024-05-31" } };
const after = { source: historySource, query: statute, page: 1, filters: { effectiveOn: "2024-06-01" } };
const bill = { source: "tbmm-teklif", query: docket, page: 1, filters: {} };
const rationale = { source: "tbmm-gerekce", query: billId, page: 1, filters: {} };
const regulation = { source: "kanun", query: "Binaların Yangından Korunması", page: 1, filters: { legislationType: "yonetmelik" } };
const communique = { source: "kanun", query: "beslenme bildirimi", page: 1, filters: { searchIn: "content", legislationType: "teblig" } };
const committee = { source: "tbmm-komisyon", query: "143", page: 1, filters: { period: 28 } };
const minutes = { source: "tbmm-tutanak", query: "öğretmenlik mesleği", page: 1,
    filters: { period: 28, from: "2024-06-01", to: "2024-07-31" } };
const extra = mode === "--extended" ? [regulation, communique, committee, minutes] : [];
const approved = [before, after, bill, rationale, ...extra];
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...approved.flatMap(input => ["--approve-search", JSON.stringify(input)])], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 110_000);
const pacing = livePacer();
const tbmm = "www.tbmm.gov.tr";
const cdn = "cdn.tbmm.gov.tr";
const mevzuat = "www.mevzuat.gov.tr";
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

async function call(name, args) {
    const response = await request("tools/call", { name, arguments: args });
    const value = JSON.parse(response.content[0].text);
    if (response.isError) throw new Error(JSON.stringify({ name, code: value.code, retryAt: value.retryAt, guidance: value.guidance?.sourceUrl }));
    assert.deepEqual(response.structuredContent, value);
    return value;
}

async function search(input, hosts) {
    await pacing.before(hosts);
    try {
        const result = await call("public_search", input);
        assert.equal(result.status, "ok", JSON.stringify({ status: result.status, message: result.message, source: input.source }));
        return result.sources;
    } finally {
        pacing.after(hosts);
    }
}

async function plan(input) {
    const preview = await call("public_source_list", input);
    assert.equal(preview.networkRequested, false);
    return preview;
}

async function datedEvidence() {
    for (const input of [before, after]) {
        const preview = await plan({ query: naturalStatute, effectiveOn: input.filters.effectiveOn });
        assert.deepEqual(preview.arguments.searches, [input]);
        assert.deepEqual(preview.candidates[0].historicalWindow, {
            article: "madde 43", paragraph: "2", from: "2011-10-01", reviewedThrough: "2024-06-01"
        });
        const rows = await search(preview.arguments.searches[0], [cdn]);
        assert.equal(rows.length, 1);
        const row = rows[0];
        assert.equal(row.state, "historical-version");
        assert.equal(row.details.paragraph, "2");
        assert.equal(row.details.asOf, input.filters.effectiveOn);
        assert.match(row.details.passageSha256, /^[a-f0-9]{64}$/);
        assert.equal(new URL(row.details.originalTextEvidenceUrl).hostname, cdn);
        assert.equal(new URL(row.details.amendmentTextEvidenceUrl).hostname, cdn);
        assert.equal(new URL(row.url).hostname, "www.resmigazete.gov.tr");
        if (input === before) {
            assert.equal(row.details.effectiveThrough, "2024-05-31");
            assert.equal(row.details.textProvenance, "official-original-extract");
            assert.match(row.text, /tefhim veya/u);
            assert.match(row.text, /bir hafta/u);
        } else {
            assert.equal(row.details.enactment, "7499");
            assert.equal(row.details.textProvenance, "locally-reconstructed-from-official-texts");
            assert.match(row.text, /tebliği tarihinden itibaren iki hafta/u);
            assert.doesNotMatch(row.text, /tefhim veya/u);
        }
        console.log(JSON.stringify({ scenario: "dated-law", asOf: row.details.asOf, paragraph: row.details.paragraph,
            effectiveThrough: row.details.effectiveThrough, enactment: row.details.enactment,
            provenance: row.details.textProvenance, gazetteUrl: row.url, textEvidenceUrl: row.details.textEvidenceUrl }));
    }
}

async function parliamentEvidence() {
    const preview = await plan({ query: "TBMM 2/2239 esas numaralı kanun teklifinin gerekçesi", intent: "parliament" });
    assert.deepEqual(preview.arguments.searches, [bill]);
    const proposals = await search(preview.arguments.searches[0], [tbmm]);
    const proposal = proposals.find(row => row.esasNo === docket);
    assert.ok(proposal);
    assert.equal(proposal.id, "tbmm-teklif:" + billId);
    const proposalUrl = new URL(proposal.url);
    assert.equal(proposalUrl.hostname, tbmm);
    assert.equal(proposalUrl.pathname, "/Yasama/KanunTeklifi/" + billId);

    const actualBillId = proposalUrl.pathname.split("/").at(-1);
    const rationalePlan = await plan({ query: actualBillId, intent: "parliament" });
    assert.deepEqual(rationalePlan.arguments.searches, [rationale]);
    assert.equal(proposal.nextAction.tool, "public_search");
    assert.deepEqual(proposal.nextAction.arguments, rationale);
    assert.equal(proposal.nextAction.approvalFlag, "--approve-search");
    assert.deepEqual(proposal.nextAction.approvalArguments, rationale);
    const evidence = await search(proposal.nextAction.arguments, [tbmm, cdn]);
    assert.equal(evidence.length, 1);
    const excerpt = evidence[0];
    assert.equal(excerpt.esasNo, docket);
    assert.equal(excerpt.details.proposalUrl, proposal.url);
    assert.equal(excerpt.state, "rationale-excerpt");
    assert.match(excerpt.sha256, /^[a-f0-9]{64}$/);
    assert.match(excerpt.details.page, /^[1-9][0-9]*$/);
    assert.match(excerpt.text, /GENEL GEREKÇE/u);
    assert.equal(new URL(excerpt.url).hostname, cdn);
    console.log(JSON.stringify({ scenario: "proposal-rationale", docket, proposalDate: proposal.decisionDate,
        proposalTitle: proposal.title, proposalUrl: proposal.url, officialPdf: excerpt.url,
        page: excerpt.details.page, sha256: excerpt.sha256 }));
}

async function secondaryLegislation() {
    let failed = false;
    for (const input of [regulation, communique]) {
        try {
            const rows = await search(input, [mevzuat]);
            assert.ok(rows.length > 0);
            assert.ok(rows.every(row => new URL(row.url).hostname === mevzuat && row.text === ""));
            const allowed = input === communique ? /^teblig$/ : /-yonetmeligi$/;
            assert.ok(rows.every(row => allowed.test(row.legislationType)));
            const row = rows[0];
            console.log(JSON.stringify({ scenario: "secondary-legislation", type: row.legislationType,
                title: row.title, url: row.url, coverage: "metadata" }));
        } catch (error) {
            failed = true;
            console.error(JSON.stringify({ scenario: "secondary-legislation", query: input.query, error: error.message }));
        }
    }
    if (failed) throw new Error("At least one secondary legislation check failed.");
}

async function committeeEvidence() {
    const rows = await search(committee, [tbmm]);
    const row = rows.find(item => /öğretmenlik mesleği/iu.test(item.title));
    assert.ok(row, "The official proposal should be identifiable in committee report no. 143.");
    const url = new URL(row.url);
    assert.ok([tbmm, cdn].includes(url.hostname));
    assert.ok(row.id.startsWith("tbmm-komisyon:"));
    console.log(JSON.stringify({ scenario: "committee-report", title: row.title, id: row.id, url: row.url }));
}

async function minutesEvidence() {
    const rows = await search(minutes, [tbmm]);
    const row = rows.find(item => item.decisionDate >= minutes.filters.from && item.decisionDate <= minutes.filters.to);
    assert.ok(row);
    assert.match(row.details.periodAndYear, /\b28\b/u);
    assert.match(row.details.page, /^[1-9][0-9]*$/);
    const minutesUrl = new URL(row.url);
    assert.equal(minutesUrl.hostname, tbmm);
    assert.equal(minutesUrl.pathname, "/Tutanaklar/Tutanak");
    assert.equal(minutesUrl.searchParams.get("BaslangicSayfa"), row.details.page);
    console.log(JSON.stringify({ scenario: "parliament-minutes", date: row.decisionDate, page: row.details.page,
        id: row.id, url: row.url }));
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "dated-law-parliament-check", version: "1" } });
    send({ method: "notifications/initialized" });
    const uncovered = await plan({ query: naturalStatute.replace("2. fıkrası", "1. fıkrası"), effectiveOn: "2024-06-01" });
    assert.equal(uncovered.arguments, null);
    assert.equal(uncovered.candidates[0].historicalWindow.paragraph, "2");
    assert.ok(uncovered.candidates[0].scopeWarning);
    const scenarios = [datedEvidence, parliamentEvidence];
    if (mode === "--extended") scenarios.push(secondaryLegislation, committeeEvidence, minutesEvidence);
    for (const scenario of scenarios) {
        try {
            await scenario();
        } catch (error) {
            process.exitCode = 1;
            console.error(JSON.stringify({ scenario: scenario.name, error: error.message }));
        }
    }
    server.stdin.end();
    const [code] = await exited;
    assert.equal(code, 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
