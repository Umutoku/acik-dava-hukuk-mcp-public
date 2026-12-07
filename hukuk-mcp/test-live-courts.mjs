import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-courts.mjs ASSEMBLY STATE_DIRECTORY [source ...]");
const cases = [
    ["aym-norm", "kararlarbilgibankasi.anayasa.gov.tr", "mülkiyet"],
    ["aym-individual", "kararlarbilgibankasi.anayasa.gov.tr", "mülkiyet"],
    ["uyusmazlik", "kararlar.uyusmazlik.gov.tr", "kamulaştırma"],
    ["sayistay-daire", "www.sayistay.gov.tr", "ihale"],
    ["sayistay-temyiz", "www.sayistay.gov.tr", "ihale"],
    ["sayistay-genel", "www.sayistay.gov.tr", "ihale"],
    ["yargitay-portal", "karararama-services.yargitay.gov.tr", "kira bedeli", "karararama.yargitay.gov.tr"],
    ["danistay-portal", "bedesten.adalet.gov.tr", "idari işlem", "karararama.danistay.gov.tr"],
    ["uyap-emsal", "bedesten.adalet.gov.tr", "işe iade", "emsal.uyap.gov.tr"],
    ["kyb", "kyb.uyap.gov.tr", "hakaret"],
].filter(([source]) => selected.length === 0 || selected.includes(source));
assert.ok(cases.length > 0, "No cases selected.");
const inputs = cases.map(([source, , query]) => ({ source, query,
    ...(source === "yargitay-portal" && { filters: { court: "6. Hukuk Dairesi", from: "2015-01-01", to: "2015-12-31" } }),
}));
const server = spawn("dotnet", [
    resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...inputs.flatMap(input => ["--approve-search", JSON.stringify(input)]),
], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 195_000);
const last = new Map();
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
        clientInfo: { name: "court-portals-check", version: "1" },
    });
    send({ method: "notifications/initialized" });
    for (const [index, [source, host, , linkHost = host]] of cases.entries()) {
        const wait = (last.get(host) ?? 0) + 4100 - Date.now();
        if (wait > 0) await delay(wait);
        const parameters = { name: "public_search", arguments: inputs[index] };
        const reply = await request("tools/call", parameters);
        last.set(host, Date.now());
        const value = JSON.parse(reply.content[0].text);
        if (reply.isError) {
            console.log(JSON.stringify({ source, ...value }));
            process.exitCode = 1;
            continue;
        }
        assert.equal(value.searchScope, source === "uyusmazlik" ? "uyusmazlik-first-page" : source);
        assert.ok(value.sources.length > 0, JSON.stringify({ source, status: value.status, total: value.total }));
        assert.ok(value.sources.every(row => row.source === source && new URL(row.url).host === linkHost));
        assert.ok(value.sources.some(row => row.decisionDate));
        if (source === "yargitay-portal") assert.equal(value.filter.scope, "returned-page-only");
        if (source === "danistay-portal" || source === "uyap-emsal") assert.equal(value.hasMore, false);
        const again = JSON.parse((await request("tools/call", parameters)).content[0].text);
        assert.equal(again.cached, true);
        const first = value.sources.find(row => row.esasNo && row.kararNo && row.decisionDate) ??
            value.sources.find(row => row.kararNo && row.decisionDate) ?? value.sources[0];
        console.log(JSON.stringify({ source, total: value.total, records: value.sources.length,
            docket: first.esasNo, decision: first.kararNo, date: first.decisionDate,
            completeCitations: value.sources.filter(row => row.esasNo && row.kararNo && row.decisionDate).length,
            exampleUrl: first.url, cachedRepeat: true }));
    }
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
