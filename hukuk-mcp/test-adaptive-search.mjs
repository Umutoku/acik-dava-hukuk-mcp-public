import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { existsSync, mkdtempSync, readdirSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , testAssembly] = process.argv;
assert.ok(testAssembly, "Usage: node test-adaptive-search.mjs TEST_DLL");

const state = mkdtempSync(join(tmpdir(), "hukuk-mcp-adaptive-search-"));
const server = spawn("dotnet", [resolve(testAssembly), "--batch-fixture-server", state],
    { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const timeout = setTimeout(() => server.kill(), 45_000);
let id = 0;

function send(message) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function request(method, params = {}) {
    send({ id: ++id, method, params });
    const response = await lines.next();
    assert.equal(response.done, false, `No response for ${method}.`);
    const item = JSON.parse(response.value);
    assert.equal(item.id, id);
    assert.ok(item.result, response.value);
    return item.result;
}

async function batch(args) {
    const reply = await request("tools/call", { name: "public_search_batch", arguments: args });
    assert.notEqual(reply.isError, true, JSON.stringify(reply));
    assert.deepEqual(reply.structuredContent, JSON.parse(reply.content[0].text));
    return reply.structuredContent;
}

function attempts() {
    const journal = join(state, "network-journal");
    return existsSync(journal) ? readdirSync(journal).filter(name => name.endsWith(".json")).length : 0;
}

try {
    await request("initialize", {
        protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "adaptive-search-acceptance", version: "1" }
    });
    send({ method: "notifications/initialized" });

    const courtFilters = { court: "3. Daire", from: "2021-01-01", to: "2021-12-31" };
    const exactApproved = { source: "yargitay", query: "kira bedelinin tespiti", page: 1, filters: courtFilters };
    const requiresApproval = { source: "danistay", query: "feshin geçersizliği ve işe iade", page: 1, filters: {} };
    const initial = await batch({ searches: [
        { source: "yargitay", query: "kira tespit davası", filters: courtFilters },
        { source: "danistay", query: "işe iade" }
    ] });
    assert.deepEqual(initial.runs.map(run => run.status), ["page-filter-empty", "no-results"]);
    assert.equal(initial.cards.length, 0);
    assert.equal(initial.refinement.status, "mixed-approval");
    const { arguments: approved, approvalArguments: pending, candidates, localApprovalArgs } = initial.refinement;
    assert.deepEqual(candidates.map(({ source, reason, status, after }) => [source, reason, status, after]), [
        ["yargitay", "page-filter-empty", "ready", exactApproved],
        ["danistay", "no-results", "needs-review", requiresApproval]
    ]);
    assert.deepEqual(approved, { searches: [exactApproved] });
    assert.deepEqual(pending, { searches: [requiresApproval] });
    assert.equal(initial.refinement.executed, null);
    assert.equal(localApprovalArgs[0], "--approve-search-batch");
    assert.deepEqual(JSON.parse(localApprovalArgs[1]), pending);
    assert.equal(attempts(), 2, "Refinement must not send automatically");

    const unapproved = await batch(pending);
    assert.equal(unapproved.runs[0].status, "needs-review");
    const altered = await batch({ searches: [
        { ...exactApproved, filters: { ...courtFilters, to: "2022-12-31" } }
    ] });
    assert.equal(altered.runs[0].status, "needs-review");
    assert.equal(attempts(), 2, "Changed query or filter cannot inherit approval");

    const recovered = await batch(approved);
    assert.equal(recovered.runs[0].status, "ok");
    assert.equal(recovered.cards.length, 1);
    assert.equal(recovered.refinement.status, "not-needed");
    assert.equal(recovered.refinement.arguments, null);
    assert.equal(attempts(), 3);

    const nextPage = await batch({ autoRefine: true, searches: [
        { source: "yargitay", query: "kıdem tazminatı", filters: { court: "3. Daire" } }
    ] });
    assert.equal(nextPage.refinement.status, "continue-first");
    assert.equal(nextPage.refinement.executed, null);
    assert.equal(nextPage.continuation.arguments.searches[0].page, 2);
    assert.equal(nextPage.continuation.arguments.autoRefine, true);
    assert.deepEqual(nextPage.refinement.candidates, []);
    const exact = await batch({ searches: [
        { source: "danistay", query: "işe iade", filters: { kararNo: "2021/123" } }
    ] });
    assert.equal(exact.refinement.status, "no-safe-alternative");
    assert.deepEqual(exact.refinement.candidates, []);

    const beforeAuto = attempts();
    const automatic = await batch({ autoRefine: true, searches: [
        { source: "yargitay", query: "konaklama hizmeti" },
        { source: "danistay", query: "işe iade" }
    ] });
    assert.equal(automatic.counts.uniqueRecords, 0);
    assert.equal(automatic.refinement.status, "mixed-approval");
    assert.equal(automatic.refinement.arguments, null);
    assert.deepEqual(automatic.refinement.approvalArguments, pending);
    assert.equal(automatic.refinement.executed.counts.uniqueRecords, 1);
    assert.deepEqual(automatic.refinement.executed.runs.map(({ source, status }) => [source, status]), [["yargitay", "ok"]]);
    assert.equal(attempts(), beforeAuto + 2, "Automatic mode sends initial and exactly preapproved retry only");

    const beforeBounded = attempts();
    const bounded = await batch({ autoRefine: true, searches: [{ source: "danistay", query: "kira tespit davası" }] });
    assert.equal(bounded.refinement.executed.runs[0].status, "no-results");
    assert.equal(bounded.refinement.executed.refinement, undefined);
    assert.equal(attempts(), beforeBounded + 2, "Automatic mode must stop after one round");

    const lastVariant = await batch({ searches: [{ source: "danistay", query: "kira bedeli tespiti" }] });
    assert.equal(lastVariant.refinement.status, "no-safe-alternative");
    assert.equal(lastVariant.refinement.approvalArguments, null, "Variant chain must not return to a prior query");

    server.stdin.end();
    assert.equal((await exited)[0], 0);
    console.log("Adaptive search stdio OK · filtered and empty runs · explicit and automatic exact approved follow-up · unapproved and altered scopes send zero · one-round cap · pagination preferred · no identifier rewrite or loop");
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) {
        server.kill();
        await exited;
    }
    if (dirname(resolve(state)) === resolve(tmpdir()))
        rmSync(state, { recursive: true, force: true });
}
