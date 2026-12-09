import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory, mode] = process.argv;
assert.ok(assembly && stateDirectory && (mode === undefined || mode === "--plan-only"),
    "Usage: node test-live-institutional-source-plans.mjs ASSEMBLY STATE_DIRECTORY [--plan-only]");

const kvkk = "kvkk-decisions";
const kvkkHost = "www.kvkk.gov.tr";
const day = "2022-12-23";
const decision = "2022/1358";
const exact = { source: kvkk, query: decision, page: 1, filters: { from: day, to: day } };
const keywords = { source: kvkk, query: "çerez", page: 1, filters: {} };
const celex = "32016R0679";
const hudoc = "43835/11 ENG";

const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...[exact, keywords].flatMap(input => ["--approve-search", JSON.stringify(input)]),
    ...[{ source: "eurlex", identifier: celex }, { source: "hudoc-metadata", identifier: hudoc }]
        .flatMap(input => ["--approve-official", JSON.stringify(input)])], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 125_000);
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

async function call(name, args, hosts = []) {
    await pacing.before(hosts);
    try {
        const response = await request("tools/call", { name, arguments: args });
        const result = JSON.parse(response.content[0].text);
        if (response.isError)
            throw new Error(JSON.stringify({ tool: name, code: result.code, retryAt: result.retryAt, guidance: result.guidance?.sourceUrl }));
        if (response.structuredContent)
            assert.deepEqual(response.structuredContent, result);
        return result;
    } finally {
        pacing.after(hosts);
    }
}

async function plan(args, source) {
    const preview = await call("public_source_list", args);
    assert.equal(preview.networkRequested, false);
    assert.deepEqual(preview.candidates.map(candidate => candidate.source), [source]);
    const [candidate] = preview.candidates;
    assert.equal(candidate.capabilities.requiresLocalApproval, true);
    return { candidate, preview };
}

async function namedInstitutions() {
    const preview = await call("public_source_list", { query: "KVKK ve Rekabet Kurumu çerez kararları" });
    assert.equal(preview.networkRequested, false);
    assert.equal(preview.arguments, null);
    assert.deepEqual(preview.candidates.map(candidate => candidate.source), [kvkk, "competition-decisions"]);
    for (const candidate of preview.candidates) {
        assert.equal(candidate.nextTool, "public_search");
        assert.equal(candidate.nextArguments, null);
        assert.match(candidate.scopeWarning, /ayrı arama ifadesi/);
    }
    const separate = await plan({ query: "KVKK çerez" }, kvkk);
    assert.deepEqual(separate.preview.arguments.searches, [keywords]);
    console.log("Named institutions plan OK · separate source candidates · no automatic mixed query");
}

async function kvkkEvidence() {
    const topic = await plan({ query: "KVKK çerez" }, kvkk);
    assert.deepEqual(topic.preview.arguments.searches, [keywords]);
    assert.equal(topic.candidate.capabilities.queryMode, "keywords");
    assert.equal(topic.candidate.capabilities.pagination.mode, "search-pages");
    const matches = await call(topic.candidate.nextTool, topic.candidate.nextArguments, [kvkkHost]);
    assert.ok(matches.sources.length > 0);
    assert.ok(matches.sources.every(row => row.details.proof === "official-directory"));

    const numbered = await plan({ query: "KVKK " + decision, from: day, to: day }, kvkk);
    assert.deepEqual(numbered.preview.arguments.searches, [exact]);
    assert.equal(numbered.candidate.capabilities.queryMode, "identifier");
    assert.equal(numbered.candidate.capabilities.dateFilters.scope, "returned-page");
    assert.equal(numbered.candidate.capabilities.pagination.mode, "single-page");
    const verified = await call(numbered.candidate.nextTool, numbered.candidate.nextArguments, [kvkkHost]);
    assert.equal(verified.status, "ok");
    assert.equal(verified.sources.length, 1);
    const [record] = verified.sources;
    assert.equal(record.kararNo, decision);
    assert.equal(record.decisionDate, day);
    assert.equal(record.details.documentKind, "decision-summary");
    assert.equal(record.details.proof, "official-source-verified");
    assert.equal(new URL(record.url).hostname, kvkkHost);
    assert.match(record.sha256, /^[0-9a-f]{64}$/);
    console.log(JSON.stringify({ scenario: "kvkk", topicRecords: matches.sources.length,
        topicProof: matches.sources[0].details.proof, decision: record.kararNo, decisionOn: record.decisionDate,
        documentKind: record.details.documentKind, identifierProof: record.details.proof, officialUrl: record.url }));
}

async function metadataEvidence({ name, source, input, host, number, tool, officialHost }) {
    const planned = await plan({ query: input }, source);
    const { candidate, preview } = planned;
    assert.equal(preview.arguments, null);
    assert.equal(candidate.capabilities.queryMode, "identifier");
    assert.equal(candidate.capabilities.evidence.level, "metadata");
    assert.equal(candidate.nextTool, tool);
    const result = await call(candidate.nextTool, candidate.nextArguments, [host]);
    assert.equal(result.networkUsed, true);
    assert.equal(result.document.number, number);
    assert.equal(result.document.language, "ENG");
    assert.equal(result.document.preview, "");
    assert.equal(new URL(result.document.sourceUrl).hostname, officialHost);
    assert.match(result.sha256, /^[0-9a-f]{64}$/);
    console.log(JSON.stringify({ scenario: name, number: result.document.number, date: result.document.date,
        language: result.document.language, coverage: result.document.coverage, officialUrl: result.document.sourceUrl,
        relatedDocuments: result.relatedDocuments?.length ?? 0 }));
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "institutional-source-plan-check", version: "1" } });
    send({ method: "notifications/initialized" });
    await namedInstitutions();
    const cases = mode === "--plan-only" ? [] : [
        ["kvkk", kvkkEvidence],
        ["eurlex", () => metadataEvidence({ name: "eurlex", source: "eurlex", input: celex,
            host: "publications.europa.eu", number: celex, tool: "public_eu_legislation_metadata", officialHost: "eur-lex.europa.eu" })],
        ["hudoc", () => metadataEvidence({ name: "hudoc", source: "hudoc", input: hudoc,
            host: "hudoc.echr.coe.int", number: "43835/11", tool: "public_court_metadata", officialHost: "hudoc.echr.coe.int" })]
    ];
    for (const [name, verify] of cases) {
        try {
            await verify();
        } catch (error) {
            process.exitCode = 1;
            console.error(JSON.stringify({ scenario: name, error: error.message }));
        }
    }
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
