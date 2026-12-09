import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { copyFileSync, existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , assembly, evidence, live] = process.argv;
assert.ok(assembly && (!live || live === "--live"),
    "Usage: node test-procurement-handoffs.mjs ASSEMBLY [OFFICIAL_BULLETIN_PDF] [--live]");

const ikn = "2023/22977";
const bulletinDate = "2023-01-11";
const label = "Kamu İhale Bülteni " + bulletinDate;
const knownDigest = "b9cee68d80b79f8ab4014afb89a22539695c5b9a81b72b4d2c047ef967ecf1b1";
const identifier = "2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6";
const decision = { source: "kik-decision-copy", identifier };
const copyUrl = "https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=" + identifier;
const tender = { source: "ekap-tenders", query: "edevlet: " + ikn, page: 1, filters: {} };
const relatedTender = { ...tender, query: "edevlet: 2026/1621650" };
const fixture = mkdtempSync(join(tmpdir(), "hukuk-procurement-handoffs-"));
const state = join(fixture, "state");
const manifest = join(fixture, "public-index.json");
const entries = [];
const digest = bytes => createHash("sha256").update(bytes).digest("hex");

function add(id, body, sourceLabel = label) {
    const path = id + ".txt";
    writeFileSync(join(fixture, path), body);
    entries.push({ id, path, title: id, sourceLabel, sha256: digest(body) });
}
add("exact", "İhale Kayıt No: 2023 / 22977.");
add("larger-id", "İhale Kayıt No: 2023/229770.");
add("suffix-id", "İhale Kayıt No: 2023/22977AB.");
add("other-terms", "2023 yılının kayıt sırası 22977.");
add("other-edition", "İhale Kayıt No: 2023/22977.", "Kamu İhale Bülteni 2023-01-31");
if (evidence) {
    assert.equal(digest(readFileSync(evidence)), knownDigest);
    const path = "selected-bulletin.pdf";
    copyFileSync(evidence, join(fixture, path));
    entries.push({
        id: "official-bulletin",
        path,
        title: "11 Ocak 2023 Kamu İhale Bülteni",
        sourceLabel: label,
        sha256: knownDigest,
        sourceUrl: "https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx",
    });
}
writeFileSync(manifest, JSON.stringify({ scope: "public", documents: entries }));

const args = [resolve(assembly), "--state-directory", state, "--public-index-manifest", manifest];
if (live) {
    args.push("--approve-search", JSON.stringify(tender), "--approve-search", JSON.stringify(relatedTender),
        "--approve-official", JSON.stringify(decision));
}

const server = spawn("dotnet", args, { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const timeout = setTimeout(() => server.kill(), live ? 90_000 : 25_000);
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
let id = 0;

function send(message) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function request(method, params) {
    send({ id: ++id, method, params });
    const line = await lines.next();
    assert.equal(line.done, false, "MCP reply was missing for " + method);
    const message = JSON.parse(line.value);
    assert.equal(message.id, id);
    assert.ok(message.result, line.value);
    return message.result;
}

async function call(name, args, expectedError = false) {
    const response = await request("tools/call", { name, arguments: args });
    const value = response.structuredContent ?? JSON.parse(response.content[0].text);
    assert.equal(response.isError === true, expectedError, JSON.stringify(value).slice(0, 400));
    return value;
}

try {
    await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "procurement-handoff-acceptance", version: "1" } });
    send({ method: "notifications/initialized" });

    const plan = await call("public_source_list", { query: copyUrl });
    assert.equal(plan.networkRequested, false);
    const copy = plan.candidates.find(candidate => candidate.source === "kik-decision-copy")?.nextAction;
    assert.equal(copy?.tool, "public_official_preview");
    assert.deepEqual(copy.arguments, decision);
    assert.deepEqual(copy.approvalArguments, decision);
    assert.equal(copy.approvalFlag, "--approve-official");
    assert.equal(plan.arguments, null, "A decision copy is not a batch search.");

    for (const query of [
        copyUrl + "&unexpected=1",
        "https://ekap.kik.gov.tr.example.invalid/EKAP/Vatandas/KurulKararGoster.aspx?KararId=" + identifier,
        "2026/UM.IV-2866",
    ]) {
        const fallback = await call("public_source_list", { query, intent: "procurement" });
        assert.equal(fallback.candidates.some(item => item.nextAction?.tool === copy.tool), false);
    }

    const legacyQuery = "2026/123456 | " + "a".repeat(22) + "5135106730" + "a".repeat(32) + " | " + "b".repeat(64);
    const legacy = await call("public_source_list", { query: legacyQuery });
    assert.equal(legacy.candidates[0].nextAction.arguments.source, "ekap-tender-detail");
    assert.equal(legacy.candidates[0].nextAction.arguments.query, legacyQuery);
    const tenderPlan = await call("public_source_list", { query: "İKN " + ikn });
    const search = tenderPlan.candidates[0].nextAction;
    assert.equal(search.tool, "public_search");
    assert.deepEqual(search.arguments, tender);
    assert.deepEqual(search.approvalArguments, tender);
    const dated = await call("public_source_list", { query: "İKN " + ikn, from: bulletinDate });
    assert.equal(dated.candidates[0].nextAction, undefined);
    assert.equal(dated.arguments, null);

    const local = { query: ikn, mode: "exact", sourceLabel: label };
    const localHits = (await call("public_local_search", local)).hits;
    assert.deepEqual(localHits.map(hit => hit.id), evidence ? ["exact", "official-bulletin"] : ["exact"]);
    const noExact = await call("public_local_search", { ...local, sha256: "a".repeat(64) });
    assert.deepEqual(noExact.hits, []);
    const caseInsensitive = await call("public_local_search", { ...local, sha256: entries[0].sha256.toUpperCase() });
    assert.deepEqual(caseInsensitive.hits.map(hit => hit.id), ["exact"]);
    for (const invalid of [{ ...local, page: 0 }, { ...local, page: 601 }, { ...local, sha256: "invalid" },
        { query: ikn, mode: "lexical", page: 4 }]) {
        assert.equal((await call("public_local_search", invalid, true)).code, "invalid-parameters");
    }
    if (evidence) {
        const selected = { ...local, sha256: knownDigest, page: 4 };
        const [hit] = (await call("public_local_search", selected)).hits;
        assert.equal(hit?.id, "official-bulletin");
        assert.equal(hit?.physicalPage, 4);
        assert.match(hit?.passage, /2023\s*\/\s*22977/);
        assert.deepEqual((await call("public_local_search", { ...selected, page: 1 })).hits, []);
        console.log(JSON.stringify({ evidence: hit.id, physicalPage: hit.physicalPage, sha256: hit.sha256 }));
    }

    if (!live) {
        assert.equal((await call(copy.tool, copy.arguments, true)).code, "needs-review");
        assert.equal((await call(search.tool, search.arguments, true)).code, "needs-review");
        assert.equal(existsSync(join(state, "network-journal")), false);
    } else {
        const documents = await call(copy.tool, copy.arguments);
        const copyRecord = documents.document;
        assert.equal(copyRecord?.kind, "procurement-board-decision");
        assert.equal(copyRecord?.number, "2026/UM.IV-2866");
        assert.deepEqual(copyRecord.nextAction.arguments, relatedTender);
        const chronology = await call(search.tool, search.arguments);
        for (const [date, type] of [[bulletinDate, "Ön İlan"], ["2023-01-31", "İhale İlanı"], ["2023-03-03", "İptal İlanı"]]) {
            const notice = chronology.sources.find(item => item.details?.noticeDate === date);
            assert.equal(notice?.details.noticeType, type);
            assert.equal(notice?.nextAction.tool, "public_local_search");
            assert.equal(notice?.nextAction.arguments.sourceLabel, "Kamu İhale Bülteni " + date);
            assert.equal(notice?.nextAction.arguments.query, ikn);
            assert.equal(notice?.nextAction.approvalFlag, "--public-index-manifest");
        }
        const dateSelected = chronology.sources.find(item => item.details?.noticeDate === bulletinDate).nextAction;
        const follow = await call(dateSelected.tool, dateSelected.arguments);
        assert.ok(follow.hits.some(hit => hit.id === "exact"));
        console.log(JSON.stringify({ officialDecision: copyRecord.number,
            notices: chronology.sources.map(row => [row.details.noticeDate, row.details.noticeType]) }));
    }

    server.stdin.end();
    assert.equal((await exited)[0], 0);
    console.log("Procurement MCP handoffs OK · canonical approvals, unsupported dates, exact IKN and physical-page PDF scope");
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) {
        server.kill();
        await exited;
    }
    rmSync(fixture, { recursive: true, force: true });
}
