import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { once } from "node:events";
import { mkdtempSync, readFileSync, readdirSync, unlinkSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , appDll, testDll] = process.argv;
assert.ok(appDll && testDll, "Usage: node test-public-cache.mjs APP_DLL TEST_DLL");
const app = resolve(appDll);
const root = mkdtempSync(join(tmpdir(), "hukuk-mcp-public-cache-"));
const cache = join(root, "cache");
const approval = join(root, "approval.json");
const list = "public_cache_list", reference = "public_local_reference";
const allowed = ["--public-cache-directory", cache, "--approve-local-reference", approval];
const searchArgs = { source: "yargitay", query: "sentetik" };

async function session(args, verify) {
    const server = spawn("dotnet", args, { stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const timeout = setTimeout(() => server.kill(), 20_000);
    const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
    let id = 0;
    async function request(method, params) {
        send({ id: ++id, method, params });
        const line = await lines.next();
        assert.equal(line.done, false);
        const response = JSON.parse(line.value);
        assert.equal(response.id, id);
        assert.ok(response.result, line.value);
        return response.result;
    }
    try {
        await request("initialize", { protocolVersion: "2025-11-25", capabilities: {},
            clientInfo: { name: "public-cache-restart-check", version: "1" } });
        send({ method: "notifications/initialized" });
        await verify(async (name, args = {}) => {
            const result = await request("tools/call", { name, arguments: args });
            return { data: JSON.parse(result.content[0].text), structured: result.structuredContent, error: result.isError === true };
        });
        server.stdin.end();
        assert.equal((await exited)[0], 0);
    } finally {
        clearTimeout(timeout);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

async function populate(state) {
    await session([resolve(testDll), "--cache-fixture-server", cache, join(root, state)], async call => {
        if (state === "state-1") {
            const failedSource = { source: "aym-norm", query: "sentetik hata" };
            const failed = await call("public_search", failedSource);
            assert.equal(failed.error, true);
            assert.equal(failed.data.code, "unavailable");
            assert.equal(failed.data.guidance.source, failedSource.source);
            assertIssueDraft(failed.data.issueDraft, "public_search", failedSource.source, "unavailable");
            assert.equal(new URL(failed.data.guidance.sourceUrl).hostname, "kararlarbilgibankasi.anayasa.gov.tr");
            assert.doesNotMatch(JSON.stringify(failed.data), /sentetik hata|SUPPRESSED-UPSTREAM-SENTINEL/);
            const batch = await call("public_search_batch", { searches: [{ ...failedSource, query: "sentetik toplu hata" }, searchArgs] });
            assert.equal(batch.error, false);
            assert.equal(batch.data.status, "partial");
            assert.equal(batch.data.runs[0].guidance.sourceUrl, failed.data.guidance.sourceUrl);
            assertIssueDraft(batch.data.runs[0].issueDraft, "public_search_batch", failedSource.source, "unavailable");
            assert.equal(batch.data.runs[1].returned, 2);
            assert.equal(batch.data.cards.length, 2);
            const audit = { source: "sayistay-audit", query: "Sentetik İdare",
                filters: { auditCategory: "genel-butce", auditYear: 2025 } };
            const statute = { source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098", articleFrom: "49" } };
            const changed = await call("public_search_batch", { searches: [audit, statute, searchArgs] });
            assert.equal(changed.error, false);
            assert.equal(changed.data.status, "partial");
            assert.equal(changed.data.runs[0].status, "source-changed");
            assert.equal(changed.data.runs[0].guidance.sourceUrl,
                "https://www.sayistay.gov.tr/reports/category/5-kamu-idareleri-denetim-raporlari");
            assert.equal(changed.data.runs[1].status, "source-changed");
            assert.equal(changed.data.runs[1].guidance.source, statute.source);
            assert.equal(new URL(changed.data.runs[1].guidance.sourceUrl).hostname, "mevzuat.adalet.gov.tr");
            assert.equal(changed.data.runs[2].returned, 2);
            assert.equal(changed.data.counts.failedSources, 2);
            assert.doesNotMatch(JSON.stringify(changed.data), /SUPPRESSED-(?:AUDIT-FORM|MALFORMED-STATUTE)-SENTINEL/);
        }
        assert.equal((await call("public_search", searchArgs)).data.sources.length, 2);
        if (state === "state-1") {
            const malformed = await call("public_read", { id: "bedesten:12" });
            assert.equal(malformed.error, true);
            assert.equal(malformed.data.code, "source-changed");
            assert.equal(malformed.data.guidance.source, "bedesten");
            assertIssueDraft(malformed.data.issueDraft, "public_read", "bedesten", "source-changed");
            assert.equal(new URL(malformed.data.guidance.sourceUrl).hostname, "mevzuat.adalet.gov.tr");
            assert.doesNotMatch(JSON.stringify(malformed.data), /SUPPRESSED-MALFORMED-DECISION-SENTINEL/);
            assert.equal((await call("public_read", { id: "bedesten:12" })).data.code, "needs-review");
            const badPdf = await call("public_official_preview",
                { source: "competition", identifier: "67e8ddfb-79e7-4da9-9c54-52d51df65311" });
            assert.equal(badPdf.error, true);
            assert.equal(badPdf.data.code, "source-changed");
            assertIssueDraft(badPdf.data.issueDraft, "public_official_preview", "competition", "source-changed");
        }
        const content = await call("public_read", { id: "bedesten:11" });
        assert.equal(content.error, false);
        assert.equal(content.data.text, "METIN-KALICI-OLMAMALI SENTETIK", JSON.stringify(content.data));
        assert.match(content.data.source.sha256, /^[a-f0-9]{64}$/);
        assert.equal((await call(list)).data.length, 2);
    });
}

function assertIssueDraft(value, tool, source, code) {
    assert.deepEqual(Object.keys(value).sort(), ["code", "observedAt", "retryAt", "source", "text", "tool", "version"]);
    assert.equal(value.tool, tool);
    assert.equal(value.source, source);
    assert.equal(value.code, code);
    assert.match(value.version, /^\d+\.\d+\.\d+/);
    assert.ok(Number.isFinite(Date.parse(value.observedAt)));
    assert.match(value.text, new RegExp(code));
    assert.doesNotMatch(JSON.stringify(value), /sentetik hata|SUPPRESSED|67e8ddfb|bedesten:12|https?:\/\//);
}

const faultCases = [["tls", "unavailable"], ["timeout", "timeout"], ["404", "not-found"],
    ["401", "blocked"], ["403", "blocked"], ["429", "rate-limited"]];
await Promise.all(faultCases.map(([fault, code]) =>
    session([resolve(testDll), "--cache-fixture-server", join(root, "fault-cache-" + fault),
        join(root, "fault-state-" + fault), fault], async call => {
        const failedSource = { source: "aym-norm", query: "sentetik hata" };
        const failed = await call("public_search", failedSource);
        assert.equal(failed.error, true);
        assert.equal(failed.data.code, code);
        assertIssueDraft(failed.data.issueDraft, "public_search", failedSource.source, code);
        assert.doesNotMatch(JSON.stringify(failed.data), /SUPPRESSED/);
        if (["401", "403", "429"].includes(fault)) {
            assert.ok(Number.isFinite(Date.parse(failed.data.retryAt)));
            assert.equal(failed.data.issueDraft.retryAt, failed.data.retryAt);
            const retry = await call("public_search", { ...failedSource, query: "sentetik toplu hata" });
            assert.equal(retry.data.code, "rate-limited");
            assert.equal(retry.data.retryAt, failed.data.retryAt);
        } else {
            assert.equal(failed.data.issueDraft.retryAt, null);
            assert.doesNotMatch(failed.data.issueDraft.text, /Yeniden deneme zamanı/);
        }
        const after = await call("public_search", searchArgs);
        assert.equal(after.error, false);
        assert.equal(after.data.sources.length, 2);
    })));

await session([resolve(testDll), "--cache-fixture-server", join(root, "agency-cache"),
    join(root, "agency-state"), "agency"], async call => {
    const source = "competition-decisions";
    const result = await call("public_search_batch", { searches: [{ source, query: "24-27/653-272" }, searchArgs] });
    assert.equal(result.error, false);
    assert.equal(result.data.status, "partial");
    const [failure, healthy] = result.data.runs;
    assert.equal(failure.status, "unavailable");
    assert.equal(failure.guidance.source, source);
    assert.equal(new URL(failure.guidance.sourceUrl).hostname, "www.rekabet.gov.tr");
    assertIssueDraft(failure.issueDraft, "public_search_batch", source, "unavailable");
    assert.doesNotMatch(JSON.stringify(failure.issueDraft), /24-27\/653-272/);
    assert.equal(healthy.returned, 2);
    assert.equal(result.data.cards.length, 2);
});

await session([resolve(testDll), "--cache-fixture-server", join(root, "publication-cache"),
    join(root, "publication-state"), "publication-sources"], async call => {
    const failures = [
        [{ source: "tbb", query: "2026/832" }, "unavailable", "www.barobirlik.org.tr"],
        [{ source: "rtuk", query: "2026/42/4" }, "rate-limited", "www.rtuk.gov.tr"],
        [{ source: "seddk", query: "1399" }, "source-changed", "www.seddk.gov.tr"]
    ];
    const result = await call("public_search_batch", { searches: [...failures.map(([search]) => search), searchArgs] });
    assert.equal(result.error, false);
    assert.equal(result.data.status, "partial");
    assert.equal(result.data.counts.failedSources, failures.length);
    for (const [index, [search, code, host]] of failures.entries()) {
        const failure = result.data.runs[index];
        assert.equal(failure.status, code);
        assert.equal(new URL(failure.guidance.sourceUrl).hostname, host);
        assertIssueDraft(failure.issueDraft, "public_search_batch", search.source, code);
        assert.ok(!JSON.stringify(failure.issueDraft).includes(search.query));
    }
    assert.ok(Number.isFinite(Date.parse(result.data.runs[1].retryAt)));
    assert.equal(result.data.runs.at(-1).returned, 2);
    assert.equal(result.data.cards.length, 2);
    const following = await call("public_search", searchArgs);
    assert.equal(following.error, false);
    assert.equal(following.data.sources.length, 2);
});

await session([resolve(testDll), "--cache-fixture-server", join(root, "regulatory-cache"),
    join(root, "regulatory-state"), "regulatory-publications"], async call => {
    const sgk = { source: "sgk", query: "2022/14" };
    const tspb = { source: "tspb", query: "genelge:58" };
    const batch = await call("public_search_batch", { searches: [sgk, tspb, searchArgs] });
    assert.equal(batch.error, false);
    assert.equal(batch.data.status, "partial");
    const [malformed, limited, healthy] = batch.data.runs;
    assert.equal(malformed.status, "source-changed");
    assert.equal(limited.status, "rate-limited");
    assert.ok(Number.isFinite(Date.parse(limited.retryAt)));
    assertIssueDraft(malformed.issueDraft, "public_search_batch", sgk.source, malformed.status);
    assertIssueDraft(limited.issueDraft, "public_search_batch", tspb.source, limited.status);
    assert.doesNotMatch(JSON.stringify(batch.data), /SUPPRESSED-UPSTREAM-SENTINEL/);
    assert.equal(healthy.returned, 2);
    assert.equal(batch.data.cards.length, 2);
    const following = await call("public_search", searchArgs);
    assert.equal(following.error, false);
    assert.equal(following.data.sources.length, 2);
});

await session([resolve(testDll), "--cache-fixture-server", join(root, "civic-trade-cache"),
    join(root, "civic-trade-state"), "civic-and-trade"], async call => {
    const sbb = { source: "sbb-yillik", query: "2027" };
    const trade = { source: "trade-remedy", query: "sorusturma:2026/22" };
    const batch = await call("public_search_batch", { searches: [sbb, trade, searchArgs] });
    assert.equal(batch.error, false);
    assert.equal(batch.data.status, "partial");
    const [malformed, limited, healthy] = batch.data.runs;
    assert.equal(malformed.status, "source-changed");
    assert.equal(limited.status, "rate-limited");
    assert.ok(Number.isFinite(Date.parse(limited.retryAt)));
    assertIssueDraft(malformed.issueDraft, "public_search_batch", sbb.source, malformed.status);
    assertIssueDraft(limited.issueDraft, "public_search_batch", trade.source, limited.status);
    assert.doesNotMatch(JSON.stringify(batch.data), /SUPPRESSED-UPSTREAM-SENTINEL/);
    assert.equal(healthy.returned, 2);
    assert.equal(batch.data.cards.length, 2);
    const following = await call("public_search", searchArgs);
    assert.equal(following.error, false);
    assert.equal(following.data.sources.length, 2);
});

await session([resolve(testDll), "--cache-fixture-server", join(root, "european-cache"),
    join(root, "european-state"), "european-publications"], async call => {
    const edpb = { source: "edpb-register", query: "18-5-5" };
    const execution = { source: "hudoc-exec", query: "28749/18" };
    const batch = await call("public_search_batch", { searches: [edpb, execution, searchArgs] });
    assert.equal(batch.error, false);
    assert.equal(batch.data.status, "partial");
    const [malformed, limited, healthy] = batch.data.runs;
    assert.equal(malformed.status, "source-changed");
    assert.equal(limited.status, "rate-limited");
    assert.ok(Number.isFinite(Date.parse(limited.retryAt)));
    assertIssueDraft(malformed.issueDraft, "public_search_batch", edpb.source, malformed.status);
    assertIssueDraft(limited.issueDraft, "public_search_batch", execution.source, limited.status);
    assert.doesNotMatch(JSON.stringify(batch.data), /SUPPRESSED-UPSTREAM-SENTINEL/);
    assert.equal(healthy.returned, 2);
    assert.equal(batch.data.cards.length, 2);
    const following = await call("public_search", searchArgs);
    assert.equal(following.error, false);
    assert.equal(following.data.sources.length, 2);
    const ohchr = { source: "ohchr-juris", query: "3761" };
    const ecli = { source: "ecli-nl", query: "ECLI:NL:HR:2016:764" };
    const subsequent = await call("public_search_batch", { searches: [ohchr, ecli, searchArgs] });
    assert.equal(subsequent.error, false);
    assert.equal(subsequent.data.status, "partial");
    const [ohchrFailure, ecliLimit, unaffected] = subsequent.data.runs;
    assert.equal(ohchrFailure.status, "source-changed");
    assert.equal(ecliLimit.status, "rate-limited");
    assert.ok(Number.isFinite(Date.parse(ecliLimit.retryAt)));
    assertIssueDraft(ohchrFailure.issueDraft, "public_search_batch", ohchr.source, ohchrFailure.status);
    assertIssueDraft(ecliLimit.issueDraft, "public_search_batch", ecli.source, ecliLimit.status);
    assert.doesNotMatch(JSON.stringify(subsequent.data), /SUPPRESSED-UPSTREAM-SENTINEL/);
    assert.equal(unaffected.returned, 2);
    const lastSearch = await call("public_search", searchArgs);
    assert.equal(lastSearch.error, false);
    assert.equal(lastSearch.data.sources.length, 2);
    const hcch = { source: "hcch-status", query: "24 | TUR" };
    const wto = { source: "wto-dispute", query: "DS583" };
    const international = await call("public_search_batch", { searches: [hcch, wto, searchArgs] });
    assert.equal(international.error, false);
    assert.equal(international.data.status, "partial");
    const [treatyFailure, wtoLimit, healthyCourt] = international.data.runs;
    assert.equal(treatyFailure.status, "source-changed");
    assert.equal(wtoLimit.status, "rate-limited");
    assert.ok(Number.isFinite(Date.parse(wtoLimit.retryAt)));
    assertIssueDraft(treatyFailure.issueDraft, "public_search_batch", hcch.source, treatyFailure.status);
    assertIssueDraft(wtoLimit.issueDraft, "public_search_batch", wto.source, wtoLimit.status);
    assert.equal(healthyCourt.returned, 2);
    assert.equal((await call("public_search", searchArgs)).error, false);
});

function preview(query = "") {
    const command = spawnSync("dotnet", [app, "public-reference-preview", cache, query], {
        encoding: "utf8", timeout: 5000
    });
    assert.ifError(command.error);
    assert.equal(command.status, 0, command.stderr);
    return JSON.parse(command.stdout);
}
const saveApproval = grant => writeFileSync(approval, JSON.stringify(grant));

await populate("state-1");
const paths = readdirSync(cache).filter(name => name.endsWith(".entry")).map(name => join(cache, name));
assert.equal(paths.length, 2);
for (const path of paths) {
    const bytes = readFileSync(path, "utf8");
    assert.doesNotMatch(bytes, /METIN-KALICI-OLMAMALI|SUPPRESSED-MALFORMED|"(?:text|query)"\s*:/);
}
const firstApproval = preview();
assert.equal(firstApproval.bundle.count, 2);
saveApproval(firstApproval.approval);

await session([app, ...allowed], async call => {
    const replay = await call(list);
    assert.equal(replay.error, false);
    assert.deepEqual(replay.data.map(card => card.id), ["bedesten:11", "bedesten:12"]);
    assert.equal(replay.data[0].version, 2);
    assert.match(replay.data[0].sha256, /^[a-f0-9]{64}$/);
    assert.equal(replay.data[1].sha256, "");
    assert.ok(replay.data.every(card => card.text === ""));
    assert.equal(replay.structured.total, 2);
    assert.equal(replay.structured.skipped, 0);
    assert.equal((await call(list, { query: "HUKUK DAİRESİ" })).data.length, 2);
    assert.equal((await call(list, { query: "2021/123" })).data[0].id, "bedesten:12");
    assert.equal((await call(list, { query: null })).data.code, "invalid-parameters");
    assert.equal((await call("public_search", searchArgs)).data.code, "needs-review");
    assert.equal((await call("public_read", { id: "bedesten:11" })).data.code, "needs-review");

    const broken = paths.find(path => JSON.parse(readFileSync(path, "utf8")).record.id === "bedesten:12");
    const healthy = paths.find(path => path !== broken);
    const modified = JSON.parse(readFileSync(broken, "utf8"));
    writeFileSync(broken, "{\"version\":");
    writeFileSync(join(cache, "f".repeat(64) + ".entry"), readFileSync(healthy));
    writeFileSync(join(cache, "abandoned.tmp"), "interrupted write");
    const recovered = await call(list);
    assert.deepEqual(recovered.data.map(card => card.id), ["bedesten:11"]);
    assert.equal(recovered.structured.skipped, 2);
    assert.equal((await call(reference)).data.code, "needs-review");
    modified.record.title = "Onaysız değiştirilmiş künye";
    writeFileSync(broken, JSON.stringify(modified));
    assert.equal((await call(list)).structured.skipped, 2);

    const revocable = preview("2020/123");
    saveApproval(revocable.approval);
    unlinkSync(approval);
    assert.equal((await call(reference)).data.code, "needs-review");
    saveApproval({ ...revocable.approval, expiresAt: "2020-01-01T00:00:00Z" });
    assert.equal((await call(reference)).data.code, "needs-review");
    writeFileSync(approval, "\uFEFF" + JSON.stringify(revocable.approval));
    const delivery = await call(reference);
    assert.equal(delivery.error, false);
    assert.deepEqual(delivery.data, revocable.bundle);
    assert.equal(delivery.data.networkUsed, false);
    assert.doesNotMatch(JSON.stringify(delivery.data), /METIN-KALICI-OLMAMALI|"text"\s*:/);
    assert.equal((await call(reference)).data.code, "needs-review");
    unlinkSync(approval);
});

await populate("state-2");
await session([app, ...allowed], async call => {
    const recovered = await call(list);
    assert.equal(recovered.data.length, 2);
    assert.equal(recovered.structured.skipped, 1);
    assert.equal((await call(reference)).data.code, "needs-review");
});
assert.equal(readdirSync(cache).filter(name => name.endsWith(".tmp")).length, 1);
console.log("Public cache OK · malformed statute and decision isolated · actual MCP restart · metadata only · corrupt and interrupted files · repair · scoped and revocable reference");
