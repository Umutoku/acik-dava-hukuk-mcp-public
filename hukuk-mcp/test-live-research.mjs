import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , assembly, stateDirectory, mode] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-research.mjs ASSEMBLY STATE_DIRECTORY [--dedupe]");
const baseline = [
    { source: "kanun", query: "6098 madde 49" },
    { source: "bedesten", query: "kira" },
    { source: "yargitay", query: "kira" },
];

async function withSession(approvals, action) {
    const child = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
        ...approvals.flatMap(input => ["--approve-search", JSON.stringify(input)])],
    { stdio: ["pipe", "pipe", "inherit"] });
    const exit = once(child, "exit");
    const output = createInterface({ input: child.stdout })[Symbol.asyncIterator]();
    const timer = setTimeout(() => child.kill(), 135_000);
    let id = 0;
    const send = fields => child.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...fields }) + "\n");
    async function request(method, params) {
        send({ id: ++id, method, params });
        const line = await output.next();
        assert.equal(line.done, false, "MCP process closed before replying.");
        const reply = JSON.parse(line.value);
        assert.equal(reply.id, id);
        assert.ok(reply.result, JSON.stringify(reply.error));
        return reply.result;
    }
    try {
        await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
            clientInfo: { name: "research-check", version: "1" } });
        send({ method: "notifications/initialized" });
        const result = await action(async (name, args) => {
            const result = await request("tools/call", { name, arguments: args });
            assert.notEqual(result.isError, true, result.content[0].text);
            return JSON.parse(result.content[0].text);
        });
        child.stdin.end();
        assert.equal((await exit)[0], 0);
        return result;
    } finally {
        clearTimeout(timer);
        if (child.exitCode === null && child.signalCode === null) child.kill();
    }
}

function show(name, result) {
    console.log(JSON.stringify({ name, status: result.status, counts: result.counts,
        runs: result.runs.map(run => ({ source: run.source, status: run.status, returned: run.returned,
            cached: run.cached, retryAt: run.retryAt })), multipleEvidence: result.cards.filter(card => card.evidence.length > 1).length }));
}

if (mode === "--dedupe") {
    const searches = ["bedesten", "yargitay"].map(source => ({ source,
        query: "Özel Daire bozma kararına karşı direnilmiştir" }));
    await withSession(searches, async call => {
        const result = await call("public_search_batch", { searches });
        show("deduplication", result);
        assert.equal(result.status, "ok");
        assert.ok(result.counts.mergedRecords > 0, "Expected a common record from the overlapping source scopes.");
        assert.ok(result.cards.some(card => new Set(card.evidence.map(item => item.requestedSource)).size === 2));
    });
} else {
    await runRefinement();
}

async function runRefinement() {
    const draft = await withSession(baseline, async call => {
        const initial = await call("public_search_batch", { searches: baseline });
        show("initial", initial);
        assert.equal(initial.status, "ok");
        assert.ok(initial.runs.every(run => run.returned > 0));
        assert.ok(initial.runs.some(run => run.article?.address === "madde 49"));
        const preview = await call("public_search_refine",
            { searches: baseline, mode: "replace", focus: "kira bedelinin tespiti" });
        assert.deepEqual(preview.changes.map(change => change.changed), [false, true, true]);
        assert.equal(preview.networkRequested, false);
        assert.equal(preview.localApprovalArgs.length, 4);
        const beforeApproval = await call("public_search_batch", preview.arguments);
        show("without-new-approval", beforeApproval);
        assert.equal(beforeApproval.status, "partial");
        assert.equal(beforeApproval.runs[0].cached, true);
        assert.deepEqual(beforeApproval.runs.slice(1).map(run => run.status), ["needs-review", "needs-review"]);
        return preview.arguments;
    });

    await withSession(draft.searches, async call => {
        const retried = await call("public_search_batch", draft);
        show("refined", retried);
        assert.equal(retried.status, "ok");
        assert.ok(retried.runs.every(run => run.returned > 0 && !run.cached));
        assert.equal(retried.cards.reduce((sum, card) => sum + card.evidence.length, 0), retried.counts.returnedRecords);
        const repeated = await call("public_search_batch", draft);
        show("cached-repeat", repeated);
        assert.ok(repeated.runs.every(run => run.cached));
        assert.equal(repeated.counts.uniqueRecords, retried.counts.uniqueRecords);
    });
}
