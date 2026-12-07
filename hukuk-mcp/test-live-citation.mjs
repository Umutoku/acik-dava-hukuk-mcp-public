import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-citation.mjs ASSEMBLY STATE_DIRECTORY");
const input = { source: "yargitay", query: "kira bedeli", filters: { court: "Hukuk Dairesi" } };

async function session(extra, useClient) {
    const server = spawn("dotnet", [
        resolve(assembly), "--state-directory", resolve(stateDirectory),
        "--approve-search", JSON.stringify(input), ...extra,
    ], { stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const deadline = setTimeout(() => server.kill(), 95_000);
    let id = 0;
    const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");

    async function request(method, params) {
        send({ id: ++id, method, params });
        const line = await lines.next();
        assert.equal(line.done, false);
        const response = JSON.parse(line.value);
        assert.equal(response.id, id);
        assert.ok(response.result, JSON.stringify(response.error));
        return response.result;
    }

    try {
        await request("initialize", {
            protocolVersion: "2025-11-25", capabilities: {},
            clientInfo: { name: "local-official-citation-check", version: "1" },
        });
        send({ method: "notifications/initialized" });
        const result = await useClient(async (name, args, errorCode) => {
            const response = await request("tools/call", { name, arguments: args });
            const value = JSON.parse(response.content[0].text);
            if (errorCode) assert.equal(value.code, errorCode);
            else assert.notEqual(response.isError, true, JSON.stringify(value));
            return value;
        });
        server.stdin.end();
        assert.equal((await exited)[0], 0);
        return result;
    } finally {
        clearTimeout(deadline);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

const current = id => ({ source: "kanun", query: id });
const historical = { source: "mevzuat-surum", query: "6100 madde 127", filters: { effectiveOn: "2020-07-28" } };
const official = [
    { source: "eurlex", identifier: "32016R0679" },
    { source: "eurlex", identifier: "reg/2016/679/oj" },
    { source: "infocuria", identifier: "ECLI:EU:C:2020:559" },
];
const wait = () => delay(4100);
const approve = (key, value) => [key, typeof value === "string" ? value : JSON.stringify(value)];

const chosen = "bedesten:1238641400";
const record = { key: "madde", kind: "statute", identifier: "6100 madde 371" };
const extra = [...approve("--approve-read", chosen), ...[current(record.identifier), historical].flatMap(value => approve("--approve-search", value)),
    ...official.flatMap(value => approve("--approve-official", value))];
await session(extra, async call => {
    const search = await call("public_search", input);
    const source = search.sources.find(item => item.id === chosen);
    assert.ok(source, "Known public decision is absent from the first Bedesten result page.");
    await wait();
    const decision = { key: "bedesten", kind: "decision", identifier: chosen, court: "9. Hukuk Dairesi",
        esasNo: "2026/5764", kararNo: "2026/10588", date: "2026-11-10" };
    const claims = [decision, record, { key: "tarihsel", kind: "statute", identifier: historical.query, asOf: "2020-07-28" },
        ...official.map((value, index) => ({ kind: value.source, identifier: index === 1
            ? "https://eur-lex.europa.eu/eli/" + value.identifier : value.identifier, key: "ab-" + index, language: "ENG" }))];
    const checked = await call("public_citation_verify", { claims, links: [{ from: "bedesten", to: "madde" }, { from: "madde", to: "bedesten" }] });
    const edge = checked.graph.links.find(link => link.from === "bedesten" && link.to === "madde");
    console.log(JSON.stringify({ stage: "chain", checks: checked.checks.map(item => ({ key: item.claim.key, status: item.status, code: item.code, evidence: item.evidence })), links: checked.graph.links }));
    assert.deepEqual(checked.checks.map(check => [check.claim.key, check.status, check.code]),
        claims.map(claim => [claim.key, "verified", null]));
    assert.equal(edge?.status, "verified", JSON.stringify(checked.graph));
    assert.ok(edge.passage);
    assert.equal(checked.graph.links.find(link => link.from === "madde")?.status, "unresolved");
    assert.equal(checked.checks[2].evidence.asOf, "2020-07-28");
    assert.equal(checked.checks[3].evidence.celex, "32016R0679");
    assert.equal(checked.checks[4].evidence.celex, "32016R0679");
    assert.equal(checked.checks[5].evidence.ecli, "ECLI:EU:C:2020:559");
    assert.equal(checked.checks[5].evidence.translationStatus, "unverified");
    assert.equal(checked.checks[5].evidence.kind, "eu-judgment");
    const excerpt = await call("public_citation_verify", { claims: [{ ...decision, passage: edge.passage }] });
    assert.equal(excerpt.checks[0].passage, edge.passage);
    const conflict = await call("public_citation_verify", { claims: [{ ...decision, kararNo: "2020/999999", sha256: "0".repeat(64) }] });
    assert.equal(conflict.checks[0].status, "conflict");
    assert.deepEqual(conflict.checks[0].fields, ["kararNo", "sha256"]);
});

