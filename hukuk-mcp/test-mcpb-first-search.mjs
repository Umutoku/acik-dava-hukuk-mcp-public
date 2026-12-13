import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { existsSync, mkdtempSync, readFileSync, readdirSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , directory, mode] = process.argv;
assert.ok(directory && (!mode || mode === "--live"), "Usage: node test-mcpb-first-search.mjs EXTRACTED_BUNDLE [--live]");
const root = resolve(directory);
const manifest = JSON.parse(readFileSync(join(root, "manifest.json"), "utf8"));
const config = manifest.server.mcp_config;
const home = mode === "--live" ? join(root, "..", "MCPB test profili") : mkdtempSync(join(tmpdir(), "Hukuk MCP Türkçe "));
const expand = value => value.replaceAll("${__dirname}", root).replaceAll("${HOME}", home);
const state = join(home, ".acik-dava-hukuk", "state");
const journal = join(state, "network-journal");
const existing = new Set(existsSync(journal) ? readdirSync(journal) : []);
const records = () => existsSync(journal)
    ? readdirSync(journal).filter(name => name.endsWith(".json") && !existing.has(name))
    : [];
assert.equal(manifest.server.entry_point, "server/HukukMcp.exe");
assert.equal(resolve(expand(config.command)), join(root, manifest.server.entry_point));
const args = config.args.map(expand);
assert.deepEqual(args, ["--state-directory", home + "/.acik-dava-hukuk/state", "--interactive-public-approval", "true"]);
const search = { source: "yargitay", query: "kira bedeli", page: 1 };

async function session(forms, run) {
    const server = spawn(expand(config.command), args, { cwd: root, stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const deadline = setTimeout(() => server.kill(), 60_000);
    const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
    async function exchange(message) {
        send(message);
        const line = await lines.next();
        assert.ok(!line.done, "MCP session closed unexpectedly");
        const reply = JSON.parse(line.value);
        assert.ok(!reply.error, JSON.stringify(reply.error));
        return reply;
    }
    const call = (id, name, input = {}) => exchange({ id, method: "tools/call", params: { name, arguments: input } });
    try {
        const init = await exchange({ id: 1, method: "initialize", params: {
            protocolVersion: "2025-11-25", capabilities: forms ? { elicitation: { form: {} } } : {},
            clientInfo: { name: "bundle-acceptance", version: "1" }
        } });
        assert.equal(init.result.serverInfo.version, manifest.version);
        send({ method: "notifications/initialized" });
        const list = await exchange({ id: 2, method: "tools/list", params: {} });
        assert.equal(list.result.tools.length, 14);
        assert.ok(list.result.tools.every(tool => tool.name.startsWith("public_")));
        await run(call, exchange);
        server.stdin.end();
        assert.equal((await exited)[0], 0);
    } finally {
        clearTimeout(deadline);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

await session(false, async call => {
    const fallback = await call(3, "public_search", search);
    assert.equal(fallback.result.isError, true);
    const error = JSON.parse(fallback.result.content[0].text);
    assert.equal(error.code, "needs-review");
    assert.match(error.message, /--approve-search /);
    assert.equal(records().length, 0);
});

await session(true, async (call, exchange) => {
    const prompt = await call(3, "public_search", search);
    assert.equal(prompt.method, "elicitation/create");
    assert.match(prompt.params.message, /Bedesten/);
    assert.ok(prompt.params.message.includes(search.query));
    assert.equal(prompt.params.requestedSchema.properties.allowPublicRequests.default, false);
    assert.equal(records().length, 0);
    const cancelled = await exchange({ id: prompt.id, result: { action: "cancel" } });
    assert.equal(cancelled.id, 3);
    assert.equal(JSON.parse(cancelled.result.content[0].text).code, "approval-declined");
    const catalogue = await call(4, "public_source_list");
    assert.ok(JSON.parse(catalogue.result.content[0].text).sources.length > 0);
    assert.equal(records().length, 0);
    console.log("MCPB offline OK · public only · no form fallback · cancel · catalogue recovered · zero requests");
    if (mode !== "--live") return;

    const retry = await call(5, "public_search", search);
    assert.equal(retry.method, "elicitation/create");
    assert.equal(retry.params.message, prompt.params.message);
    const response = await exchange({ id: retry.id, result: { action: "accept", content: { allowPublicRequests: true } } });
    assert.equal(response.id, 5);
    const data = JSON.parse(response.result.content[0].text);
    const logs = records().map(name => JSON.parse(readFileSync(join(journal, name), "utf8")));
    console.log(JSON.stringify({ logs, code: data.code, retryAt: data.retryAt, count: data.sources?.length }));
    assert.notEqual(response.result.isError, true);
    assert.equal(logs.length, 1);
    assert.equal(logs[0].host, "bedesten.adalet.gov.tr");
    assert.equal(logs[0].httpStatus, 200);
    assert.ok(data.sources.some(row => row.id.startsWith("bedesten:") && row.esasNo && row.kararNo && row.decisionDate));
    console.log("MCPB live OK · approved first search · official decision metadata");
});
