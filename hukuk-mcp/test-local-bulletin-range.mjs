import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { basename, dirname, join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , assembly, firstOfficial, secondOfficial, outcomeOfficial] = process.argv;
assert.ok(assembly && firstOfficial,
    "Usage: node test-local-bulletin-range.mjs ASSEMBLY OFFICIAL_20230111_PDF [OFFICIAL_20230131_PDF [OUTCOME_PDF]]");
const working = mkdtempSync(join(tmpdir(), "hukuk-bulletin-range-"));
const manifest = join(working, "public-index.json");
const state = join(working, "state");
const archive = "https://ekap.kik.gov.tr/ekap/ilan/bultenindirme.aspx";
const bulletinPortal = "https://ekapv2.kik.gov.tr/sorgulamalar";
const ikn = "2023/22977";
const knownHash = "b9cee68d80b79f8ab4014afb89a22539695c5b9a81b72b4d2c047ef967ecf1b1";
const knownSecondHash = "91d40b5e465767eccd48ee16bea1e3e78fce7f7fc39444b0bb3c07fcdfee09c2";
const sha = bytes => createHash("sha256").update(bytes).digest("hex");
const documents = [];
const original = readFileSync(firstOfficial);
assert.equal(sha(original), knownHash);

function add(id, edition, bytes, sourceUrl = archive, outcome = false) {
    const name = "BULTEN_" + edition + "_DANISMANLIK" + (outcome ? "_SONUC" : "") + ".pdf";
    const path = id + "/" + name;
    mkdirSync(join(working, id));
    writeFileSync(join(working, path), bytes);
    const document = { id, path, title: id, sourceLabel: "Kamu İhale Bülteni", sha256: sha(bytes), sourceUrl };
    documents.push(document);
    return document;
}

function save(grants) {
    writeFileSync(manifest, JSON.stringify({ scope: "public", documents: grants }));
}

const fixture = pdf([
    "KAMU IHALE BULTENI", "31 OCAK 2023 - SayI 4792", "ICINDEKILER", "2023/22977 cocuk hastanesi"
], [
    "1. IHALE ILANLARI", "Ihale kayit numarasi : 2023/22977", "cocuk hastanesi proje hazirligi",
    "2. IHALE IPTAL ILANLARI", "Ihale kayit numarasi : 2023/999", "bagimsiz park sulama sistemi"
]);
add("official-jan11", "11012023", original);
const later = add(secondOfficial ? "official-jan31" : "synthetic-jan31", "31012023",
    secondOfficial ? readFileSync(secondOfficial) : fixture, secondOfficial ? bulletinPortal : archive);
add("relabeled-edition", "12012023", fixture);
add("untrusted-url", "31012023", fixture, "https://example.invalid/ekap");
add("synthetic-padded-day", "09012023", pdf([
    "KAMU IHALE BULTENI", "09 OCAK 2023 - SayI 4776", "1. IHALE ON ILANLARI",
    "Ihale kayit numarasi : 2023/22977", "cocuk hastanesi proje hazirligi"
]));
save(documents);

const server = spawn("dotnet", [resolve(assembly), "--state-directory", state, "--public-index-manifest", manifest],
    { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const timeout = setTimeout(() => server.kill(), 35_000);
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
let id = 0;

function send(message) {
    server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function ask(method, params) {
    send({ id: ++id, method, params });
    const line = await lines.next();
    assert.equal(line.done, false, method);
    const response = JSON.parse(line.value);
    assert.equal(response.id, id);
    assert.ok(response.result, line.value);
    return response.result;
}

async function call(args, expectedError = false) {
    const result = await ask("tools/call", { name: "public_local_search", arguments: args });
    assert.equal(result.isError === true, expectedError, result.content[0].text);
    if (!expectedError)
        assert.deepEqual(result.structuredContent, JSON.parse(result.content[0].text));
    return result.structuredContent ?? JSON.parse(result.content[0].text);
}

try {
    await ask("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "bulletin-range-test", version: "1" } });
    send({ method: "notifications/initialized" });
    const input = { query: ikn, mode: "exact", bulletin: { from: "2023-01-11", to: "2023-01-31" } };
    const lookup = await call(input);
    assert.equal(lookup.scope, "approved-local-ekap-bulletins");
    assert.equal(lookup.networkRequested, false);
    assert.deepEqual(lookup.hits.map(({ publicationDate, noticeType }) => [publicationDate, noticeType]),
        [["2023-01-11", "on-ilan"], ["2023-01-31", "ilk-ilan"]]);
    assert.equal(lookup.hits[0].sourceUrl, archive);
    assert.equal(lookup.hits[0].sha256, knownHash);
    assert.equal(lookup.hits[0].physicalPage, 4);
    assert.match(lookup.hits[0].passage, /2023\s*\/\s*22977/);
    if (secondOfficial) {
        assert.equal(lookup.hits[1].sourceUrl, bulletinPortal);
        assert.equal(lookup.hits[1].sha256, knownSecondHash);
        assert.equal(lookup.hits[1].physicalPage, 4);
    } else {
        assert.equal(lookup.hits[1].physicalPage, 2);
    }
    assert.equal(lookup.editions.find(edition => edition.id === "relabeled-edition").status, "edition-date-unverified");
    assert.ok(lookup.uncoveredDates.includes("2023-01-12"));
    assert.equal(lookup.uncoveredDates.length, 19);
    assert.equal(lookup.editions.some(edition => edition.id === "untrusted-url"), false);
    const paddedDay = await call({ ...input, bulletin: { from: "2023-01-09", to: "2023-01-09" } });
    assert.equal(paddedDay.hits[0]?.id, "synthetic-padded-day");
    assert.equal(paddedDay.hits[0]?.publicationDate, "2023-01-09");
    console.log(JSON.stringify({
        scope: lookup.scope,
        networkRequested: lookup.networkRequested,
        uncoveredDateCount: lookup.uncoveredDates.length,
        editions: lookup.editions.map(({ id, publicationDate, status, pagesScanned }) =>
            ({ id, publicationDate, status, pagesScanned })),
        chronology: lookup.hits.map(({ id, ikn: number, publicationDate, noticeType, physicalPage, sha256 }) =>
            ({ id, number, publicationDate, noticeType, physicalPage, sha256 }))
    }));
    const limited = await call({ ...input, limit: 1 });
    assert.equal(limited.totalMatches, 2);
    assert.equal(limited.truncated, true);

    const topic = await call({ query: secondOfficial ? "çocuk altyapı" : "çocuk hastanesi", bulletin: input.bulletin });
    const planned = await ask("tools/call", { name: "public_source_list", arguments: {
        query: secondOfficial ? "çocuk altyapı" : "çocuk hastanesi",
        intent: "procurement", from: input.bulletin.from, to: input.bulletin.to
    } });
    const plan = planned.structuredContent ?? JSON.parse(planned.content[0].text);
    const bulletin = plan.candidates.find(candidate => candidate.source === "ekap-bulletin");
    assert.equal(bulletin.nextTool, "public_local_search");
    assert.deepEqual(await call(bulletin.nextArguments), topic);
    const tourism = await call({ query: "turizm konaklama", bulletin: input.bulletin });
    assert.equal(tourism.networkRequested, false);
    assert.equal(tourism.uncoveredDates.length, 19);
    console.log(JSON.stringify({ query: "turizm konaklama", hits: tourism.totalMatches,
        coveredEditions: tourism.editions.filter(edition => edition.pagesScanned > 0).length,
        uncoveredDates: tourism.uncoveredDates.length }));
    assert.ok(topic.hits.some(hit => hit.id === "official-jan11" && hit.noticeStartPage === 4));
    if (secondOfficial) {
        assert.ok(topic.hits.some(hit => hit.id === later.id && hit.ikn === ikn && hit.noticeStartPage === 4));
    } else {
        assert.deepEqual(topic.hits.map(hit => hit.id), ["official-jan11", later.id]);
        const mixedNotices = await call({ query: "çocuk sulama",
            bulletin: { from: "2023-01-31", to: "2023-01-31" } });
        assert.deepEqual(mixedNotices.hits, [], "Terms from two notices on a physical page must not be combined.");
    }
    const exactBound = await call({ ...input, sha256: knownHash });
    assert.deepEqual(exactBound.hits.map(hit => hit.id), ["official-jan11"]);
    const consultancy = await call({ ...input, bulletin: { ...input.bulletin, procurementType: "danismanlik", bulletinSection: "ilan" } });
    assert.deepEqual(consultancy.hits, lookup.hits);
    for (const filter of [{ procurementType: "hizmet" }, { bulletinSection: "sonuc" }]) {
        const empty = await call({ ...input, bulletin: { ...input.bulletin, ...filter } });
        assert.equal(empty.hits.length, 0);
        assert.equal(empty.uncoveredDates.length, 21);
        assert.deepEqual(empty.partialDates, []);
    }
    const partial = add("synthetic-partial", "18012023", pdf([
        "KAMU IHALE BULTENI", "18 OCAK 2023 - SayI 4781", "1. IHALE ILANLARI",
        "Ihale kayit numarasi : 2023/22977"
    ], []));
    save(documents);
    const partialResult = await call(input);
    assert.equal(partialResult.editions.find(edition => edition.id === partial.id).status, "partial");
    assert.deepEqual(partialResult.partialDates, ["2023-01-18"]);
    assert.ok(!partialResult.uncoveredDates.includes("2023-01-18"));
    documents.pop();
    save(documents);
    if (outcomeOfficial) {
        const outcomeBytes = readFileSync(outcomeOfficial);
        assert.equal(sha(outcomeBytes), "058d68604a36d46170ac30627d6a4962304696720b231d23617ae6412b6a3488");
        const outcome = add("official-outcomes", "31012023", outcomeBytes, bulletinPortal, true);
        save(documents);
        const outcomeResult = await call({ query: "danışmanlık", bulletin: {
            ...input.bulletin, procurementType: "danismanlik", bulletinSection: "sonuc"
        } });
        assert.deepEqual(outcomeResult.editions.map(edition=>edition.id), [outcome.id]);
        assert.ok(outcomeResult.editions[0].pagesScanned > 0);
        assert.equal(outcomeResult.editions[0].status, "scanned");
        assert.equal(outcomeResult.uncoveredDates.length, 20);
        assert.ok(outcomeResult.hits.every(hit=>hit.bulletinSection==="sonuc"));
        console.log(JSON.stringify({ outcomeEditionPages: outcomeResult.editions[0].pagesScanned,
            outcomeTopicMatches: outcomeResult.totalMatches, uncoveredDates: outcomeResult.uncoveredDates.length }));
        documents.pop();
        save(documents);
    }
    for (const args of [
        { ...input, bulletin: { ...input.bulletin, procurementType: "turizm" } },
        { ...input, bulletin: { ...input.bulletin, bulletinSection: "gecersiz" } },
        { ...input, page: 4 }, { ...input, mode: "vector" }, { ...input, query: "22977" },
        { ...input, bulletin: { from: "2023-02-01", to: "2023-01-01" } },
        { ...input, bulletin: { from: "2023-01-01", to: "2023-02-01" } },
        { ...input, bulletin: { from: "2023-01-11" } },
        { ...input, bulletin: { from: "2023-01-11", to: "2023-01-11", path: "BULTEN.pdf" } },
    ]) {
        assert.equal((await call(args, true)).code, "invalid-parameters");
    }

    writeFileSync(join(working, later.path), "replacement");
    const altered = await call(input);
    assert.deepEqual(altered.hits.map(hit => hit.id), ["official-jan11"]);
    assert.equal(altered.editions.find(edition => edition.id === later.id).status, "approved-file-unavailable");
    save(documents.filter(document => document.id !== "official-jan11"));
    assert.deepEqual((await call(input)).hits, [], "Revoked manifest grant must not survive in the same MCP process.");
    assert.equal(existsSync(join(state, "network-journal")), false);
    console.log("Multi-day bulletin MCP OK · chronology, exact and topic, source and date, hash and page, revocation, no network · " +
        (secondOfficial ? "two official archives" : "one official archive and one synthetic day"));
    server.stdin.end();
    assert.deepEqual(await exited, [0, null]);
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) {
        server.kill();
        await exited;
    }
    if (dirname(working) === resolve(tmpdir()) && basename(working).startsWith("hukuk-bulletin-range-"))
        rmSync(working, { recursive: true, force: true });
}

function pdf(...pages) {
    const objects = [
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [" + pages.map((_, idx) => (4 + idx * 2) + " 0 R").join(" ") + "] /Count " + pages.length + " >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"
    ];
    for (let index = 0; index < pages.length; index++) {
        const stream = "BT /F1 13 Tf 17 TL 40 790 Td " +
            pages[index].map(line => "(" + line + ") Tj T*").join(" ") + " ET\n";
        objects.push("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents " +
            (5 + index * 2) + " 0 R >>", "<< /Length " + Buffer.byteLength(stream) + " >>\nstream\n" + stream + "endstream");
    }
    let file = "%PDF-1.4\n";
    const offsets = [0];
    for (const [index, body] of objects.entries()) {
        offsets.push(Buffer.byteLength(file));
        file += (index + 1) + " 0 obj\n" + body + "\nendobj\n";
    }
    const table = Buffer.byteLength(file);
    file += "xref\n0 " + offsets.length + "\n0000000000 65535 f \n" +
        offsets.slice(1).map(offset => String(offset).padStart(10, "0") + " 00000 n \n").join("") +
        "trailer\n<< /Size " + offsets.length + " /Root 1 0 R >>\nstartxref\n" + table + "\n%%EOF\n";
    return Buffer.from(file);
}
