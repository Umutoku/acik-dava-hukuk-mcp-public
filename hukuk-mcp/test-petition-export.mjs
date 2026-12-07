import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

assert.ok(process.argv[2], "Usage: node test-petition-export.mjs ASSEMBLY [NEW_FIXTURE_DIRECTORY]");
const assembly = resolve(process.argv[2]);
const directory = process.argv[3] ? resolve(process.argv[3]) : mkdtempSync(join(tmpdir(), "hukuk-mcp-petition-"));
if (process.argv[3]) mkdirSync(directory);
const manifest = join(directory, "private.json");
const pair = { leftId: "a".repeat(32), rightId: "b".repeat(32) };
const updated = "Mahkeme: Örnek merci\nKonu: Ödeme talebi\nTarih: 18.02.2026\nTalep: 2.350 TL ve açık yargılama giderleri.";
const original = "Mahkeme: Örnek merci\nKonu: Ödeme talebi\nTarih: 10.01.2026\nTalep: 1.200 TL.";
const sha256 = bytes => createHash("sha256").update(bytes).digest("hex");
const grant = (id, filename, content, title) => {
    writeFileSync(join(directory, filename), content);
    return { id, path: filename, title, sourceLabel: "Sentetik belge", sha256: sha256(content) };
};
const left = grant(pair.leftId, "ilk.txt", original, "İlk dilekçe");
let right = grant(pair.rightId, "guncel.md", updated, "Güncel dilekçe");
const approve = (documents = [left, right]) => writeFileSync(manifest, JSON.stringify({ scope: "private", documents }));
approve();

const publicManifest = join(directory, "public.json");
const publicPassage = "Örnek kaynakta süre iki haftadır.";
const publicGrant = { ...grant("public-fixture", "kaynak.txt", publicPassage, "Sentetik kamu kaynağı"),
    sourceUrl: "https://www.mevzuat.gov.tr/MevzuatMetin/1.5.6100.pdf" };
const approvePublic = documents => writeFileSync(publicManifest, JSON.stringify({ scope: "public", documents }));
approvePublic([publicGrant]);
const publicSources = [{ id: publicGrant.id, passage: publicPassage }];
const publicFlag = ["--public-sources", publicManifest];

function cli(command, payload, flags = []) {
    const child = spawnSync("dotnet", [assembly, command, manifest, ...flags], {
        input: JSON.stringify(payload), encoding: "utf8", timeout: 15_000,
    });
    assert.ifError(child.error);
    return { exit: child.status, data: JSON.parse(child.stdout || child.stderr) };
}

function preview(kind, target) {
    const response = cli("petition-export-preview", { ...pair, kind, publicSources }, ["--target", target, ...publicFlag]);
    assert.equal(response.exit, 0, JSON.stringify(response.data));
    assert.match(response.data.previewSha256, /^[a-f0-9]{64}$/);
    assert.equal(response.data.target, target);
    assert.ok(response.data.paragraphs.some(paragraph => paragraph.text === "Kaynakça"));
    assert.ok(response.data.paragraphs.some(paragraph => paragraph.text.includes("[2] Satır 4") &&
        paragraph.text.includes("2.350 TL")));
    assert.equal(response.data.sources[1].hash, right.sha256);
    assert.equal(response.data.sources[2].sourceUrl, publicGrant.sourceUrl);
    assert.ok(response.data.paragraphs.some(paragraph => paragraph.text === "[3] Satır 1 · " + publicPassage));
    assert.equal(existsSync(target), false, "Preview wrote an output file");
    return response.data.previewSha256;
}

const save = (kind, target, fingerprint) => cli("petition-export-save", { ...pair, kind, publicSources, previewSha256: fingerprint },
    ["--approve-output", target, ...publicFlag]);
const comparison = cli("petition_compare", pair);
assert.equal(comparison.exit, 0, JSON.stringify(comparison.data));
assert.equal(comparison.data.summary.modified, 2);
assert.equal(comparison.data.fields.find(item => item.kind === "Tutarlar").added[0].value, "2.350 TL");
assert.equal(comparison.data.left.hash, left.sha256);
assert.equal(comparison.data.right.revision, right.sha256);
assert.equal(comparison.data.rows.length, 2);

const target = join(directory, "dilekce-karsilastirma.docx");
const fingerprint = preview("report", target);
assert.equal(cli("petition-export-save", { ...pair, kind: "report", previewSha256: fingerprint }, ["--target", target]).data.code, "needs-review");
assert.equal(save("report", target, undefined).data.code, "needs-review");
assert.equal(save("report", join(directory, "baska.docx"), fingerprint).data.code, "preview-mismatch");
assert.equal(save("draft", target, fingerprint).data.code, "preview-mismatch");
const udfTarget = join(directory, "dilekce-taslagi.udf");
assert.equal(cli("petition-export-preview", { ...pair, kind: "report", publicSources },
    ["--target", udfTarget, ...publicFlag]).data.code, "invalid-parameters");
assert.equal(save("draft", udfTarget, fingerprint).data.code, "preview-mismatch");
assert.equal(existsSync(udfTarget), false);
assert.equal(existsSync(target), false);
assert.equal(cli("petition-export-preview", { ...pair, kind: "report", publicSources }, ["--target", target]).data.code, "invalid-public-source");
const unsupported = cli("petition-export-preview", { ...pair, kind: "report",
    publicSources: [{ ...publicSources[0], passage: "Kaynakta bulunmayan kanıt." }] }, ["--target", target, ...publicFlag]);
assert.equal(unsupported.data.code, "passage-unverified");
approvePublic([]);
assert.equal(save("report", target, fingerprint).data.code, "needs-review");
approvePublic([publicGrant]);

approve([left]);
assert.equal(save("report", target, fingerprint).data.code, "needs-review");
approve();
writeFileSync(join(directory, right.path), updated + "\nYetkisiz içerik.");
assert.equal(save("report", target, fingerprint).data.code, "needs-review");
right = grant(right.id, right.path, updated + "\nNot: Güncel sürüm.", right.title);
approve();
assert.equal(save("report", target, fingerprint).data.code, "preview-mismatch");
right = grant(right.id, right.path, updated, right.title);
approve();

for (const [kind, name, signature] of [
    ["report", "dilekce-karsilastirma.docx", "PK"],
    ["report", "dilekce-karsilastirma.pdf", "%PDF-"],
    ["draft", "dilekce-taslagi.docx", "PK"],
    ["draft", "dilekce-taslagi.pdf", "%PDF-"],
    ["draft", "dilekce-taslagi.udf", "PK"],
]) {
    const destination = join(directory, name);
    const hash = preview(kind, destination);
    const saved = save(kind, destination, hash);
    assert.equal(saved.exit, 0, JSON.stringify(saved.data));
    assert.equal(saved.data.saved, true);
    const bytes = readFileSync(destination);
    assert.equal(bytes.subarray(0, signature.length).toString(), signature);
    assert.equal(saved.data.sha256, sha256(bytes));
    assert.equal(save(kind, destination, hash).data.code, "target-exists");
    assert.deepEqual(readFileSync(destination), bytes);
}
assert.equal(readdirSync(directory).some(name => name.endsWith(".tmp")), false);

const generatedGrant = (id, path, title) => ({
    id, path, title, sourceLabel: "Sentetik çıktı", sha256: sha256(readFileSync(join(directory, path))),
});
const word = generatedGrant("c".repeat(32), "dilekce-karsilastirma.docx", "Hazırlanan rapor");
const pdf = generatedGrant("d".repeat(32), "dilekce-taslagi.pdf", "Hazırlanan PDF");
approve([left, right, word, pdf]);
const roundtrip = cli("petition_compare", { leftId: word.id, rightId: pdf.id });
assert.equal(roundtrip.exit, 0, JSON.stringify(roundtrip.data));
assert.ok(roundtrip.data.rows.some(row => row.left.includes("Dilekçe kıyaslama raporu")));
assert.ok(roundtrip.data.rows.some(row => row.right.includes("Dilekçe taslağı") && row.rightPage === 1));
assert.ok(roundtrip.data.rows.some(row => row.right.includes("Sunulacak merci")));

const disallowed = spawnSync("dotnet", [assembly, "private-petition-mcp", manifest], { encoding: "utf8", timeout: 5000 });
assert.equal(disallowed.status, 2);
assert.equal(JSON.parse(disallowed.stderr).code, "needs-review");
const server = spawn("dotnet", [assembly, "private-petition-mcp", manifest, "--approve-private-mcp-output"],
    { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const timeout = setTimeout(() => server.kill(), 10_000);
let id = 0;
const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
async function call(method, params) {
    send({ id: ++id, method, params });
    const next = await lines.next();
    assert.equal(next.done, false);
    const message = JSON.parse(next.value);
    assert.equal(message.id, id);
    return message.result ?? message.error;
}
try {
    await call("initialize", { protocolVersion: "2025-11-25", capabilities: {},
        clientInfo: { name: "petition-contract-check", version: "1" } });
    send({ method: "notifications/initialized" });
    const listed = await call("tools/list");
    assert.deepEqual(listed.tools.map(tool => tool.name), ["petition_compare"]);
    assert.deepEqual(listed.tools[0].inputSchema.required, ["leftId", "rightId"]);
    const compared = await call("tools/call", { name: "petition_compare", arguments: pair });
    assert.equal(JSON.parse(compared.content[0].text).right.id, pair.rightId);
    const exportAttempt = await call("tools/call", { name: "petition-export-save", arguments: {} });
    assert.equal(exportAttempt.isError, true);
    approve([left]);
    const revoked = await call("tools/call", { name: "petition_compare", arguments: pair });
    assert.equal(JSON.parse(revoked.content[0].text).code, "needs-review");
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
console.log("Petition export OK · private contract · preview binding · revoke and reapproval · collision · DOCX/PDF report and DOCX/PDF/UDF draft · " + directory);
