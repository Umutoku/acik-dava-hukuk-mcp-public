import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, mode] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live.mjs ASSEMBLY STATE_DIRECTORY");

const diagnostics = mode === "--bedesten-diagnostics";
const courts = mode === "--bedesten-courts";
const lawArticles = mode === "--mevzuat-articles";
const articleOnly = mode === "--mevzuat-article-only";
const additionalLegislation = mode === "--mevzuat-content";
const lawArticleInput = { source: "kanun", query: "6098 madde 49", filters: { kind: "statute", language: "TUR" } };
const cases = additionalLegislation ? [
    { source: "kanun", query: "temerrüt faizi", filters: { searchIn: "content" } },
    { source: "kanun", query: "Binaların Yangından Korunması", filters: { legislationType: "yonetmelik" } },
    { source: "kanun", query: "beslenme bildirimi", filters: { searchIn: "content", legislationType: "teblig" } },
    { source: "kanun", query: "Tapu Sicili Tüzüğü", filters: { legislationType: "tuzuk" } },
] : articleOnly ? [lawArticleInput] : lawArticles ? [
    { source: "kanun", query: "Türk Borçlar Kanunu" },
    lawArticleInput,
] : diagnostics ? [
    { source: "yargitay", query: "kira bedeli", filters: { court: "Sentetik Eşleşmez Daire" } },
    { source: "yargitay", query: '"sentetiksozlesmedogrulamamizxpv"' },
] : courts ? [
    ["bedesten", "mülkiyet hakkı"], ["danistay", "imar planı"],
    ["istinaf", "kira bedeli"], ["yerel", "kira bedeli"],
].map(([source, query]) => ({ source, query, filters: { kind: "decision", language: "TUR" } })) : [
    {
        source: "yargitay", query: "kira bedeli",
        filters: { court: "Hukuk Dairesi", from: "2018-01-01", kind: "decision", language: "TUR" },
    },
    { source: "kanun", query: "6098", filters: { kind: "statute", language: "TUR" } },
];
const server = spawn("dotnet", [
    resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...cases.flatMap(input => ["--approve-search", JSON.stringify(input)]),
], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const output = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 65_000);
let requestId = 0;

function send(message) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function request(method, params) {
    const id = ++requestId;
    send({ id, method, params });
    const next = await output.next();
    assert.equal(next.done, false, `Missing reply for ${method}`);
    const response = JSON.parse(next.value);
    assert.equal(response.id, id);
    assert.ok(response.result, JSON.stringify(response.error));
    return response.result;
}

try {
    await request("initialize", {
        protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "official-source-live-check", version: "1.0" },
    });
    send({ method: "notifications/initialized" });
    for (const [index, input] of cases.entries()) {
        if ((diagnostics || courts || lawArticles || additionalLegislation) && index > 0) await delay(4100);
        const parameters = { name: "public_search", arguments: input };
        const response = await request("tools/call", parameters);
        const result = JSON.parse(response.content[0].text);
        if (response.isError) {
            console.log(JSON.stringify({ source: input.source, ...result }));
            process.exitCode = 1;
            if (diagnostics || courts || lawArticles || additionalLegislation) break;
            continue;
        }

        if (result.filter) {
            assert.equal(result.filter.scope, "returned-page-only");
            assert.equal(result.filter.matched, result.sources.length);
        }
        if (diagnostics && index === 0) {
            assert.equal(result.status, "page-filter-empty");
            assert.equal(result.sources.length, 0);
        }
        const expectedSources = input.source === "bedesten"
            ? ["yargitay", "danistay", "istinaf", "yerel"] : [input.source];
        assert.ok(result.sources.every(item => expectedSources.includes(item.source)));
        if (additionalLegislation) {
            const type = input.filters.legislationType ?? "kanun";
            const allowedTypes = type === "yonetmelik" ? [
                "bakanlar-kurulu-yonetmeligi", "cumhurbaskanligi-yonetmeligi", "kurum-yonetmeligi", "universite-yonetmeligi",
            ] : [type];
            const searchIn = input.filters.searchIn ?? "title";
            assert.equal(result.searchScope, `official-${type === "kanun" ? "law" : "legislation"}-${searchIn}`);
            assert.ok(result.sources.length > 0, JSON.stringify({ type, status: result.status }));
            assert.ok(result.sources.every(item => allowedTypes.includes(item.legislationType)));
            assert.ok(result.sources.every(item => new URL(item.url).host === "www.mevzuat.gov.tr"));
            assert.ok(result.sources.every(item => item.text === ""));
        } else if (lawArticles && index === 0) {
            assert.equal(result.searchScope, "official-law-title");
            assert.ok(result.sources.some(item => item.id === "kanun:6098"));
        } else if (input.source === "kanun") {
            assert.equal(result.sources[0]?.id, "kanun:6098");
            assert.match(result.sources[0].sha256, /^[a-f0-9]{64}$/);
        }
        if (input === lawArticleInput) {
            assert.equal(result.searchScope, "official-pdf-article");
            assert.equal(result.article?.address, "madde 49");
            assert.match(result.article.text, /Kusurlu ve hukuka aykırı/);
            assert.doesNotMatch(result.article.text, /MADDE\s+50\s*[-–]/i);
            assert.ok(result.article.startPage > 1);
            assert.doesNotMatch(result.article.text, /Zararın ve kusurun ispatı/i);
            assert.match(result.article.textSha256, /^[a-f0-9]{64}$/);
        }
        const repeat = JSON.parse((await request("tools/call", parameters)).content[0].text);
        assert.equal(repeat.cached, true);
        console.log(JSON.stringify({
            source: input.source, status: result.status, total: result.total,
            scanned: result.filter?.scanned, matched: result.sources.length,
            searchScope: result.searchScope,
            legislationTypes: additionalLegislation ? [...new Set(result.sources.map(item => item.legislationType))] : undefined,
            resultSources: [...new Set(result.sources.map(item => item.source))],
            statTitle: input.source === "kanun" ? result.sources.find(item => item.id === "kanun:6098")?.title : undefined,
            article: result.article ? { address: result.article.address, page: result.article.startPage, length: result.article.text.length } : undefined,
            cachedRepeat: repeat.cached,
        }));
    }

    server.stdin.end();
    const [code] = await exited;
    assert.equal(code, 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
