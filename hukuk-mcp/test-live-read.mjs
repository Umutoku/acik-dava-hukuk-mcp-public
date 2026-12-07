import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-read.mjs ASSEMBLY STATE_DIRECTORY [source ...]");
const cases = {
    bedesten: { source: "yargitay", query: "kira bedeli", filters: { court: "Hukuk Dairesi" } },
    "yargitay-portal": { source: "yargitay-portal", query: "kira bedeli",
        filters: { court: "6. Hukuk Dairesi", esasNo: "2014/10412", kararNo: "2015/7871",
            from: "2015-10-05", to: "2015-10-05" } },
    "danistay-portal": { source: "danistay-portal", query: "su tahsisi",
        filters: { esasNo: "2024/1621", kararNo: "2025/499", from: "2025-01-31", to: "2025-01-31" } },
    "uyap-emsal": { source: "uyap-emsal", query: "kira bedeli",
        filters: { esasNo: "2026/5006", kararNo: "2026/2092", from: "2026-11-11", to: "2026-11-11" } },
    "aym-norm": { source: "aym-norm", query: "2025/237", filters: { kararNo: "2026/130" } },
    "aym-individual": { source: "aym-individual", query: "2021/833",
        filters: { from: "2026-05-06", to: "2026-05-06" } },
};

async function session(input, approvedId, useClient) {
    const server = spawn("dotnet", [
        resolve(assembly), "--state-directory", resolve(stateDirectory),
        "--approve-search", JSON.stringify(input), ...(approvedId ? ["--approve-read", approvedId] : []),
    ], { stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const deadline = setTimeout(() => server.kill(), 65_000);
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
            clientInfo: { name: "local-official-read-check", version: "1" },
        });
        send({ method: "notifications/initialized" });
        const result = await useClient(async (name, args, errorCode) => {
            const response = await request("tools/call", { name, arguments: args });
            const value = JSON.parse(response.content[0].text);
            if (errorCode) assert.equal(value.code, errorCode);
            else if (response.isError) throw Object.assign(new Error("Official read call failed."), { result: value });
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

for (const [index, name] of (selected.length ? selected : ["bedesten"]).entries()) {
    const input = cases[name];
    assert.ok(input, `Unknown court case: ${name}`);
    if (index > 0) await delay(4100);
    try {
        await verify(name, input);
    } catch (error) {
        if (!error.result && error.code !== "ERR_ASSERTION") throw error;
        console.log(JSON.stringify({ name, code: error.result?.code ?? "contract-check-failed",
            retryAt: error.result?.retryAt, guidance: error.result?.guidance?.sourceUrl }));
        process.exitCode = 1;
    }
}

async function verify(name, input) {
    const chosen = await session(input, null, async call => {
        const search = await call("public_search", input);
        const record = search.sources.find(source => source.id.startsWith(name + ":") && source.kararNo &&
            source.court && source.decisionDate && (name === "aym-individual" || source.esasNo));
        assert.ok(record, JSON.stringify({ name, status: search.status, records: search.sources.length }));
        await call("public_read", { id: record.id }, "needs-review");
        return record;
    });
    await delay(4100);
    await session(input, chosen.id, async call => {
        await call("public_read", { id: chosen.id }, "needs-review");
        const search = await call("public_search", input);
        assert.ok(search.sources.some(source => source.id === chosen.id));
        await delay(4100);
        let offset = 0, segments = 0;
        let result;
        do {
            result = await call("public_read", { id: chosen.id, offset });
            assert.equal(result.source.id, chosen.id);
            assert.equal(result.source.esasNo, chosen.esasNo);
            assert.equal(result.source.kararNo, chosen.kararNo);
            assert.equal(result.source.court, chosen.court);
            assert.equal(result.source.decisionDate, chosen.decisionDate);
            assert.match(result.source.sha256, /^[a-f0-9]{64}$/);
            assert.equal(result.offset, offset);
            assert.equal(result.untrustedContent, true);
            assert.ok(result.text.length > 0 && result.text.length <= 20_000);
            const link = new URL(result.source.url);
            assert.equal(link.protocol, "https:");
            assert.ok(officialHost(name, link.hostname));
            offset = result.nextOffset;
            segments++;
            assert.ok(segments <= 16);
        } while (offset !== null);
        const repeat = await call("public_read", { id: chosen.id });
        assert.equal(repeat.source.sha256, result.source.sha256);
        console.log(JSON.stringify({ source: name, id: chosen.id, court: chosen.court, docket: chosen.esasNo,
            decision: chosen.kararNo, date: chosen.decisionDate, url: result.source.url,
            characters: result.totalCharacters, segments, state: result.source.state }));
    });
}

function officialHost(source, host) {
    const bedestenPortal = "mevzuat.adalet.gov.tr";
    return {
        bedesten: [bedestenPortal],
        "yargitay-portal": ["karararama.yargitay.gov.tr", "karararama-services.yargitay.gov.tr"],
        "danistay-portal": ["karararama.danistay.gov.tr", bedestenPortal],
        "uyap-emsal": ["emsal.uyap.gov.tr", bedestenPortal],
        "aym-norm": ["kararlarbilgibankasi.anayasa.gov.tr"],
        "aym-individual": ["kararlarbilgibankasi.anayasa.gov.tr"],
    }[source].includes(host);
}
