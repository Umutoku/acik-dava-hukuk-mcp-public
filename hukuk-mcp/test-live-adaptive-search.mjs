import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { existsSync, readdirSync, readFileSync } from "node:fs";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , assembly, stateDirectory] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-adaptive-search.mjs MCP_DLL STATE_DIRECTORY");

const source = "tspb";
const host = "tspb.org.tr";
const initial = { source, query: "Varlıkların Değerleme Esaslarına hakkında karar" };
const candidate = { source, query: "Varlıkların Değerleme Esaslarına" };
const journal = join(resolve(stateDirectory), "network-journal");
const previous = new Set(journalFiles());
const flag = "--approve-search";
const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
    flag, JSON.stringify(initial), flag, JSON.stringify(candidate)], { stdio: ["pipe", "pipe", "inherit"] });
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const exited = once(server, "exit");
const timeout = setTimeout(() => server.kill(), 45_000);
let id = 0;

function journalFiles() {
    return existsSync(journal) ? readdirSync(journal).filter(file => file.endsWith(".json")) : [];
}

function send(message) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function request(method, params) {
    send({ id: ++id, method, params });
    const line = await output.next();
    assert.equal(line.done, false, method);
    const response = JSON.parse(line.value);
    assert.equal(response.id, id);
    assert.ok(response.result, line.value);
    return response.result;
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "adaptive-live-acceptance", version: "1" } });
    send({ method: "notifications/initialized" });
    const reply = await request("tools/call", {
        name: "public_search_batch", arguments: { searches: [initial], autoRefine: true }
    });
    assert.notEqual(reply.isError, true, JSON.stringify(reply));
    const { runs, counts, refinement } = reply.structuredContent;
    assert.deepEqual(runs.map(run => run.status), ["no-results"]);
    assert.equal(counts.uniqueRecords, 0);
    assert.equal(refinement.status, "ready");
    assert.equal(refinement.candidates[0].after.query, candidate.query);
    assert.equal(refinement.arguments, null);
    assert.equal(refinement.approvalArguments, null);
    assert.equal(refinement.executed?.runs[0].status, "ok");
    assert.ok(refinement.executed.counts.uniqueRecords > 0);
    const document = new URL(refinement.executed.cards[0].document.url);
    assert.equal(document.hostname, host);
    assert.match(document.pathname, /^\/genelgeler\//);

    const attempts = journalFiles().filter(file => !previous.has(file))
        .map(file => JSON.parse(readFileSync(join(journal, file), "utf8")))
        .sort((left, right) => Date.parse(left.timestampUtc) - Date.parse(right.timestampUtc));
    assert.deepEqual(attempts.map(entry => [entry.host, entry.method, entry.outcome, entry.httpStatus]), [
        [host, "get", "succeeded", 200], [host, "get", "succeeded", 200]
    ]);
    console.log(JSON.stringify({ initial: counts.uniqueRecords, recovered: refinement.executed.counts.uniqueRecords,
        calls: attempts.length, journalGapMs: Date.parse(attempts[1].timestampUtc) - Date.parse(attempts[0].timestampUtc),
        officialUrl: document.href }));
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
