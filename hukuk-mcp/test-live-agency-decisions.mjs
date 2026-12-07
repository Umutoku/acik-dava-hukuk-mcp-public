import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { resolve } from "node:path";
import { createInterface } from "node:readline";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-agency-decisions.mjs ASSEMBLY STATE_DIRECTORY [source ...]");
const cases = [
    { source: "competition-decisions", number: "24-27/653-272", day: "2024-06-27", topic: "Başak Satış",
        kind: "decision-pdf", link: "https://www.rekabet.gov.tr/Karar?kararId=86b560e4-d81c-405e-aedb-e61ce96b40f1" },
    { source: "kvkk-decisions", number: "2022/1358", day: "2022-12-23", topic: "çerez",
        kind: "decision-summary", link: "https://www.kvkk.gov.tr/Icerik/7595/2022-1358" },
].filter(sample => !selected.length || selected.includes(sample.source));
assert.ok(cases.length);
const chosen = cases.map(sample => ({
    ...sample,
    exact: { source: sample.source, query: sample.number, filters: { from: sample.day, to: sample.day } },
    matching: { source: sample.source, query: sample.topic },
}));
const approvals = chosen.flatMap(sample => ["--approve-search", JSON.stringify(sample.exact),
    "--approve-search", JSON.stringify(sample.matching)]);
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory), ...approvals],
    { stdio: ["pipe", "pipe", "inherit"] });
const exit = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const timeout = setTimeout(() => server.kill(), 125000);
let id = 0;

async function request(method, params) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", id: ++id, method, params }) + "\n");
    const line = await lines.next();
    assert.equal(line.done, false);
    const response = JSON.parse(line.value);
    assert.equal(response.id, id);
    assert.ok(response.result, line.value);
    return response.result;
}

async function search(input) {
    const result = await request("tools/call", { name: "public_search", arguments: input });
    const data = JSON.parse(result.content[0].text);
    assert.equal(Boolean(result.isError), false, JSON.stringify(data));
    return data;
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "agency-decisions", version: "1" } });
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", method: "notifications/initialized" }) + "\n");
    for (const sample of chosen) {
        const result = await search(sample.exact);
        assert.equal(result.status, "ok");
        assert.equal(result.sources.length, 1);
        const [record] = result.sources;
        assert.equal(record.kararNo, sample.number);
        assert.equal(record.decisionDate, sample.day);
        assert.equal(record.details.documentKind, sample.kind);
        assert.equal(record.details.proof, "official-source-verified");
        assert.equal(record.url, sample.link);
        assert.match(record.sha256, /^[0-9a-f]{64}$/);
        assert.equal((await search(sample.exact)).cached, true);
        await delay(4100);

        const found = await search(sample.matching);
        assert.ok(found.sources.length > 0 && found.sources.every(row => row.kararNo && row.decisionDate &&
            row.details.documentKind === sample.kind && row.details.proof === "official-directory"), JSON.stringify(found));
        console.log(JSON.stringify({ source: sample.source, number: record.kararNo, date: record.decisionDate,
            kind: sample.kind, link: record.url, sha256: record.sha256, topicRecords: found.sources.length }));
    }
    server.stdin.end();
    const [status] = await exit;
    assert.equal(status, 0);
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null)
        server.kill();
}
