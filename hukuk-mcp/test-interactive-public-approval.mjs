import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { existsSync, mkdtempSync, readdirSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , testAssembly] = process.argv;
assert.ok(testAssembly, "Usage: node test-interactive-public-approval.mjs TEST_DLL");

async function session(capabilities, run) {
    const directory = mkdtempSync(join(tmpdir(), "hukuk-mcp-approval-"));
    const journal = join(directory, "network-journal");
    const server = spawn("dotnet", [resolve(testAssembly), "--interactive-approval-fixture", directory], {
        stdio: ["pipe", "pipe", "inherit"]
    });
    const exited = once(server, "exit");
    const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const timeout = setTimeout(() => server.kill(), 45_000);
    let lastId = 0;
    const send = item => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...item }) + "\n");
    const request = (method, params) => {
        const id = ++lastId;
        send({ id, method, params });
        return id;
    };
    async function read() {
        const line = await output.next();
        assert.ok(!line.done, "Missing MCP response");
        return JSON.parse(line.value);
    }
    async function result(id) {
        const response = await read();
        assert.equal(response.id, id);
        assert.ok(response.result, JSON.stringify(response.error));
        return response.result;
    }
    const networkCount = () => existsSync(journal) ? readdirSync(journal).filter(name => name.endsWith(".json")).length : 0;
    try {
        const initialized = await result(request("initialize", {
            protocolVersion: "2025-11-25", capabilities, clientInfo: { name: "public-approval-test", version: "1" }
        }));
        assert.match(initialized.instructions, /public_search_batch/);
        assert.ok(initialized.instructions.length <= 512);
        send({ method: "notifications/initialized" });
        await run({
            call: (name, arguments_) => request("tools/call", { name, arguments: arguments_ }),
            result, read, send, networkCount
        });
        server.stdin.end();
        assert.equal((await exited)[0], 0);
    } finally {
        clearTimeout(timeout);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

await session({ elicitation: { form: {} } }, async ({ call, result, read, send, networkCount }) => {
    const offline = await result(call("public_source_list", { query: "Yargıtay kira bedeli" }));
    assert.equal(offline.structuredContent.networkRequested, false);
    assert.equal(networkCount(), 0);

    const declineId = call("public_search", { source: "yargitay", query: "izin verilmeyen sorgu" });
    const declinePrompt = await read();
    assert.equal(declinePrompt.method, "elicitation/create");
    assert.match(declinePrompt.params.message, /izin verilmeyen sorgu/);
    assert.equal(networkCount(), 0);
    send({ id: declinePrompt.id, result: { action: "decline" } });
    const declined = await result(declineId);
    assert.equal(declined.isError, true);
    assert.equal(JSON.parse(declined.content[0].text).code, "approval-declined");
    assert.equal(networkCount(), 0);

    const cancelledId = call("public_search", { source: "yargitay", query: "izin verilmeyen sorgu" });
    const cancelPrompt = await read();
    assert.equal(cancelPrompt.method, "elicitation/create");
    send({ id: cancelPrompt.id, result: { action: "cancel" } });
    const cancelled = await result(cancelledId);
    assert.equal(cancelled.isError, true);
    assert.equal(JSON.parse(cancelled.content[0].text).code, "approval-declined");
    assert.equal(networkCount(), 0);

    const batch = { searches: [
        { source: "yargitay", query: "emsal deneyi", filters: { from: "2026-01-01" } },
        { source: "danistay", query: "yayımlanmış emsal" }
    ], maxPages: 2 };
    const id = call("public_search_batch", batch);
    const prompt = await read();
    assert.equal(prompt.method, "elicitation/create");
    assert.match(prompt.params.message, /emsal deneyi/);
    assert.match(prompt.params.message, /yayımlanmış emsal/);
    assert.match(prompt.params.message, /Sayfalar 1, 2/);
    assert.match(prompt.params.message, /2026-01-01/);
    assert.equal(prompt.params.requestedSchema.properties.allowPublicRequests.default, false);
    assert.equal(networkCount(), 0);
    send({ id: prompt.id, result: { action: "accept", content: { allowPublicRequests: true } } });
    const accepted = await result(id);
    assert.equal(accepted.structuredContent.status, "ok");
    assert.equal(accepted.structuredContent.runs.length, 4);
    assert.equal(networkCount(), 4);

    const replay = await result(call("public_search_batch", batch));
    assert.equal(replay.structuredContent.status, "ok");
    assert.ok(replay.structuredContent.runs.every(run => run.cached));
    assert.equal(networkCount(), 4);

    const changedId = call("public_search", { source: "yargitay", query: "emsal deneyi", filters: { from: "2024-01-01" } });
    const changed = await read();
    assert.equal(changed.method, "elicitation/create");
    assert.match(changed.params.message, /2024-01-01/);
    send({ id: changed.id, result: { action: "accept", content: { allowPublicRequests: false } } });
    const rejected = await result(changedId);
    assert.equal(JSON.parse(rejected.content[0].text).code, "approval-declined");
    assert.equal(networkCount(), 4);
});

await session({}, async ({ call, result, networkCount }) => {
    const fallback = await result(call("public_search", { source: "yargitay", query: "emsal deneyi" }));
    assert.equal(fallback.isError, true);
    const error = JSON.parse(fallback.content[0].text);
    assert.equal(error.code, "needs-review");
    assert.match(error.message, /--state-directory/);
    assert.match(error.message, /--approve-search /);
    assert.doesNotMatch(error.message, /emsal deneyi/);
    const batch = await result(call("public_search_batch", {
        searches: [{ source: "yargitay", query: "emsal deneyi" }]
    }));
    assert.equal(batch.structuredContent.runs[0].status, "needs-review");
    assert.match(batch.structuredContent.runs[0].message, /--approve-search-batch/);
    assert.equal(networkCount(), 0);
});

console.log("Interactive public approval stdio OK · supported client form · exact multi-source pages and filters · decline sends zero · no-capability fallback");
