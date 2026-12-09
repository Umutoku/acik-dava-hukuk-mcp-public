import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { performance } from "node:perf_hooks";
import { livePacer } from "./test-live-pacing.mjs";

const [, , assembly, stateDirectory] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-case-comparison.mjs ASSEMBLY STATE_DIRECTORY");

const topic = "kira bedelinin tespiti";
const broad = { searches: ["yargitay", "istinaf"].map(source => ({ source, query: topic })), maxPages: 1 };
const precedent = (id, docket, judgement, date, passage) => ({
    approval: { id: "bedesten:" + id, court: "3. Hukuk Dairesi", esasNo: docket, kararNo: judgement, date },
    passage
});
const older = precedent("885093100", "2022/8106", "2023/12", "2023-01-16", /ıslah suretiyle davaya konu edilen dönemi/iu);
const linked = precedent("1104772200", "2024/257", "2024/3926", "2024-11-28", /2022\/8106\s+E\.,\s+2023\/12\s+K\./iu);
const newer = precedent("1231468300", "2026/2389", "2026/3804", "2026-06-15", /yargılama giderlerinin kiraya veren üzerinde bırakılması gerektiğine/iu);
const law = { source: "kanun", query: "6098 madde 345" };
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
    "--approve-search-batch", JSON.stringify(broad),
    ...[older, linked, newer].flatMap(item => ["--approve-bedesten-reference", JSON.stringify(item.approval)]),
    "--approve-search", JSON.stringify(law)], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 115_000);
const pacing = livePacer();
const courts = ["bedesten.adalet.gov.tr"];
let requestId = 0;

const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");

async function request(method, params) {
    const id = ++requestId;
    send({ id, method, params });
    const next = await lines.next();
    assert.equal(next.done, false, "No MCP reply for " + method);
    const response = JSON.parse(next.value);
    assert.equal(response.id, id);
    assert.ok(response.result, JSON.stringify(response.error));
    return response.result;
}

async function call(name, args, hosts = []) {
    await pacing.before(hosts);
    try {
        const response = await request("tools/call", { name, arguments: args });
        const value = JSON.parse(response.content[0].text);
        if (response.isError) {
            throw Object.assign(new Error(JSON.stringify({ name, code: value.code, status: value.status,
                failureKind: value.failureKind, retryAt: value.retryAt })), { sourceCode: value.code });
        }
        assert.deepEqual(response.structuredContent, value);
        return value;
    } finally {
        pacing.after(hosts);
    }
}

async function readRecord(item, key) {
    const { id, date, court, esasNo, kararNo } = item.approval;
    const opened = await call("public_read", { id, offset: 0 }, courts);
    assert.deepEqual({ id: opened.source.id, date: opened.source.decisionDate, court: opened.source.court,
        esasNo: opened.source.esasNo, kararNo: opened.source.kararNo }, { id, date, court, esasNo, kararNo });
    assert.equal(opened.source.details.identityVerification, "official-decision-text");
    let fullText = opened.text;
    let next = opened.nextReadArguments;
    while (next !== null) {
        assert.deepEqual(next, { id, offset: fullText.length });
        const segment = await call("public_read", next);
        assert.equal(segment.source.sha256, opened.source.sha256);
        assert.ok(segment.text.length > 0);
        fullText += segment.text;
        next = segment.nextReadArguments;
    }
    assert.equal(fullText.length, opened.totalCharacters);
    const text = fullText.replace(/\s+/gu, " ");
    const match = item.passage.exec(text);
    assert.ok(match, "Expected topical passage missing for " + id);
    const passage = text.slice(match.index, match.index + 110).trim();
    assert.ok(passage.length >= 12);
    const exact = { ...opened.citationVerifyArguments.claims[0], key, passage };
    console.log(JSON.stringify({ scenario: "known-case", id, source: opened.source.url,
        decisionDate: exact.date, textLength: opened.totalCharacters }));
    return exact;
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "live-case-comparison", version: "1" } });
    send({ method: "notifications/initialized" });
    const started = performance.now();
    const found = await call("public_search_batch", broad, courts);
    console.log(JSON.stringify({ scenario: "broad-case-search", roundTripMs: Math.round(performance.now() - started),
        runs: found.runs.map(({source, status, returned}) => ({source, status, returned})),
        topFive: found.cards.slice(0, 5).map(card => card.document.id) }));
    const decisions = [];
    for (const [item, key] of [[older, "older"], [linked, "linked"], [newer, "newer"]]) {
        try {
            decisions.push(await readRecord(item, key));
        } catch (error) {
            console.error(JSON.stringify({ scenario: "known-case", id: item.approval.id, error: error.message }));
            if (["blocked", "rate-limited"].includes(error.sourceCode)) break;
        }
    }
    assert.equal(decisions.length, 3, "The three official decision passages are required for the comparison.");
    const [prior, remand, recent] = decisions;
    assert.ok(prior.date < remand.date && remand.date < recent.date);
    const statute = await call("public_search", law, ["www.mevzuat.gov.tr"]);
    const article = { ...statute.citationVerifyArguments.claims[0], key: "law" };
    const proof = await call("public_citation_verify", { claims: [prior, remand, recent, article],
        links: [{ from: "linked", to: "older" }, { from: "newer", to: "law" }, { from: "newer", to: "older" }] });
    assert.deepEqual(proof.checks.map(check => check.status), ["verified", "verified", "verified", "verified"]);
    assert.ok(proof.checks.slice(0, 3).every(check => check.passage));
    assert.ok(proof.graph.links.some(link => link.from === "linked" && link.to === "older" && link.status === "verified"));
    assert.ok(proof.graph.links.some(link => link.from === "newer" && link.to === "law" && link.status === "verified"));
    assert.ok(proof.graph.links.some(link => link.from === "newer" && link.to === "older" && link.status === "unresolved"));
    console.log(JSON.stringify({ scenario: "decision-citation-chain", checks: proof.checks.map(check => check.status),
        links: proof.graph.links.map(({from, to, status}) => ({from, to, status})) }));
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
