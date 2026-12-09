import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, symlinkSync, unlinkSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";
import { readFile } from "node:fs/promises";

assert.ok(process.argv[2], "Usage: node test-private-vault.mjs ASSEMBLY_OR_EXE [PREVIOUS_ASSEMBLY_OR_EXE]");
const current = commandFor(process.argv[2]);
const previous = process.argv[3] ? commandFor(process.argv[3]) : current;
const root = mkdtempSync(join(tmpdir(), "hukuk-mcp-encrypted-vault-"));
const folderA = join(root, "first"), folderB = join(root, "second");
mkdirSync(folderA);
mkdirSync(folderB);
const vault = join(root, "synthetic.advault"), selection = join(root, "selection.json"), grantFile = join(root, "scope.json");
const caseA = "a".repeat(32), caseB = "b".repeat(32);
const first = "1".repeat(32), second = "2".repeat(32), other = "3".repeat(32), pdfId = "4".repeat(32);
const mixedPdfId = "5".repeat(32), imageOnlyPdfId = "6".repeat(32);
const password = "synthetic vault password 2026";
const env = (secret = password) => ({ ...process.env, ACIK_DAVA_VAULT_PASSWORD: secret });
const sha256 = bytes => createHash("sha256").update(bytes).digest("hex");
const document = (id, title, folder, path, body) => {
    writeFileSync(join(folder, path), body);
    return { id, title, path, sha256: sha256(body) };
};
const long = "x".repeat(19_999) + "😀\nGecikme alacağı ve SENTETIKBELGEBIR";
const firstDocument = document(first, "İlk dilekçe", folderA, "first.txt", long);
const secondDocument = document(second, "Yeni dilekçe", folderA, "second.md", "Konu: Gecikme alacağı\nTalep: 300 TL.");
const textPage = "BT /F1 12 Tf 24 700 Td (mahkeme karari) Tj ET\n";
const imagePage = "q 36 0 0 36 24 700 cm /Scan Do Q\n";
const pdfDocument = document(pdfId, "Mahkeme PDF", folderA, "fixture.pdf", pdf(textPage));
const mixedPdf = document(mixedPdfId, "Karışık PDF", folderA, "mixed.pdf", pdf(imagePage, textPage));
const imageOnlyPdf = document(imageOnlyPdfId, "Sentetik tarama", folderA, "scan.pdf", pdf(imagePage));
const outsideDocument = document(other, "İkinci dava belgesi", folderB, "secret.txt", "Gecikme ve SADECEIKINCIDAVA");
writeFileSync(join(folderA, "not-selected.txt"), "LISTELENMEYENBELGE");
const cases = [
    { id: caseA, title: "Sentetik birinci dava", folder: folderA,
        documents: [firstDocument, secondDocument, pdfDocument, mixedPdf, imageOnlyPdf] },
    { id: caseB, title: "Sentetik ikinci dava", folder: folderB, documents: [outsideDocument] },
];
const saveSelection = cases => writeFileSync(selection, JSON.stringify({ cases }));
saveSelection(cases);

function commandFor(path) {
    const app = resolve(path);
    return /\.dll$/i.test(app) ? { executable: "dotnet", prefix: [app] } : { executable: app, prefix: [] };
}

function admin(args, secret = password, { executable, prefix } = current) {
    const child = spawnSync(executable, [...prefix, ...args], { env: env(secret), encoding: "utf8", timeout: 12_000 });
    assert.ifError(child.error);
    return { exit: child.status, data: JSON.parse(child.stdout || child.stderr) };
}
const create = (target = vault) => admin(["private-vault-create", target, selection]);
const replace = revision => admin(["private-vault-replace", vault, selection, revision]);
const created = admin(["private-vault-create", vault, selection], password, previous);
assert.equal(created.exit, 0, JSON.stringify(created.data));
const initial = created.data;
const encrypted = readFileSync(vault);
assert.equal(initial.vaultRevision, sha256(encrypted));
assert.equal(encrypted.subarray(0, 8).toString(), "ADVAULT1");
for (const privateValue of [password, "SENTETIKBELGEBIR", "SADECEIKINCIDAVA", "Sentetik birinci dava", folderA,
    Buffer.from(long).toString("base64")]) assert.ok(!encrypted.includes(privateValue));
assert.equal(create().data.code, "vault-exists");
assert.deepEqual(readFileSync(vault), encrypted);

const deniedTarget = join(root, "denied.advault");
saveSelection([{ ...cases[0], documents: [{ ...outsideDocument, path: "../second/secret.txt" }] }]);
assert.equal(create(deniedTarget).data.code, "invalid-selection");
const link = join(folderA, "linked");
symlinkSync(folderB, link, process.platform === "win32" ? "junction" : "dir");
saveSelection([{ ...cases[0], documents: [{ ...outsideDocument, path: "linked/secret.txt" }] }]);
assert.equal(create(deniedTarget).data.code, "vault-unavailable");
assert.equal(existsSync(deniedTarget), false);
saveSelection(cases);

const grant = (revision = initial, caseIds = [caseA]) => writeFileSync(grantFile, JSON.stringify({ ...revision, caseIds }));
const args = ["private-vault-mcp", vault, "--private-vault-scope", grantFile, "--approve-private-mcp-output"];
assert.equal(admin(args.slice(0, -1)).data.code, "needs-review");
grant();
const originalContract = JSON.parse(await readFile(new URL("../mcp-arac-sozlesmeleri.json", import.meta.url), "utf8"));

async function session(command, secret, verify, { executable, prefix } = current) {
    const server = spawn(executable, [...prefix, ...command], { env: env(secret), stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const timeout = setTimeout(() => server.kill(), 45_000);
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
        await request("initialize", { protocolVersion: "2025-11-25", capabilities: {}, clientInfo: { name: "vault-check", version: "1" } });
        send({ method: "notifications/initialized" });
        await verify(async (name, params = {}) => {
            const response = await request("tools/call", { name, arguments: params });
            return JSON.parse(response.content[0].text);
        }, request);
        server.stdin.end();
        assert.equal((await exited)[0], 0);
    } finally {
        clearTimeout(timeout);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

let priorHash;
await session(args, password, async (call, request) => {
    const defined = (await request("tools/list")).tools;
    assert.deepEqual(defined.map(tool => tool.name), ["case_list", "document_search", "document_read", "petition_compare"]);
    for (const tool of defined) assert.deepEqual(tool.inputSchema, originalContract.find(item => item.name === tool.name).inputSchema);
    assert.deepEqual((await call("case_list")).map(item => item.id), [caseA]);
    assert.equal((await call("case_list", { unexpected: 1 })).code, "invalid-parameters");
    const hits = await call("document_search", { query: "GECİKME" });
    assert.deepEqual(new Set(hits.map(item => item.id)), new Set([first, second]));
    assert.deepEqual(await call("document_search", { query: "LISTELENMEYENBELGE" }), []);
    assert.equal((await call("document_search", { query: "Gecikme", caseId: caseB })).code, "needs-review");
    assert.equal((await call("document_read", { id: other })).code, "needs-review");
    assert.equal((await call("public_cache_list")).code, "invalid-tool");
    assert.equal((await call("petition_compare", { leftId: first, rightId: other })).code, "needs-review");
    assert.equal((await call("petition_compare", { leftId: first, rightId: second })).left.caseId, caseA);
    const firstPart = await call("document_read", { id: first });
    assert.equal(firstPart.text, "x".repeat(19_999));
    assert.equal(firstPart.nextOffset, 19_999);
    priorHash = firstPart.textHash;
    assert.equal(firstPart.originalHash, firstDocument.sha256);
    assert.equal((await call("document_read", { id: first, offset: 19_999 })).code, "document-changed");
    const nextPart = await call("document_read", { id: first, offset: 19_999, expectedTextHash: priorHash.toUpperCase() });
    assert.equal(nextPart.text, long.slice(19_999));
    assert.equal(nextPart.nextOffset, null);
    assert.equal((await call("document_read", { id: first, offset: 20_000, expectedTextHash: priorHash })).code, "invalid-parameters");
    const page = await call("document_read", { id: pdfId });
    assert.match(page.text, /mahkeme karari/);
    assert.equal(page.passages[0].page, 1);
    const mixed = await call("document_read", { id: mixedPdfId });
    assert.equal(mixed.status, "partial");
    assert.equal(mixed.originalHash, mixedPdf.sha256);
    assert.match(mixed.text, /mahkeme karari/);
    assert.deepEqual(mixed.passages.map(passage => [passage.page, passage.method]), [[2, "pdf-text"]]);
    const scanned = await call("document_search", { query: "sentetik tarama" });
    assert.deepEqual(scanned.map(hit => [hit.id, hit.status, hit.textHash]), [[imageOnlyPdfId, "unreadable", null]]);
    const unreadable = await call("document_read", { id: imageOnlyPdfId });
    assert.equal(unreadable.code, "document-unreadable");
    assert.equal(unreadable.message, "Bu PDF’den aranabilir metin çıkarılamadı. Cihazınızda metin katmanı eklediğiniz bir kopyayı kasaya alıp yeniden deneyin.");
    unlinkSync(grantFile);
    assert.equal((await call("case_list")).code, "needs-review");
    grant(initial, [caseB]);
    assert.equal((await call("document_read", { id: first })).code, "needs-review");
    assert.match((await call("document_read", { id: other })).text, /SADECEIKINCIDAVA/);
    grant({ ...initial, vaultId: "c".repeat(32) });
    assert.equal((await call("case_list")).code, "needs-review");
});

grant();
await session(args, "synthetic wrong vault password", async call => {
    assert.equal((await call("case_list")).code, "vault-unavailable");
});
await session([], password, async call => {
    assert.equal((await call("case_list")).code, "invalid-tool");
    assert.equal((await call("document_read", { id: first })).code, "invalid-tool");
});

await session(args, password, async call => {
    assert.equal((await call("document_read", { id: first })).textHash, priorHash);
    const changed = long + "\nGÜNCEL";
    writeFileSync(join(folderA, firstDocument.path), changed);
    assert.equal(replace(initial.vaultRevision).data.code, "vault-unavailable");
    assert.deepEqual(readFileSync(vault), encrypted);
    assert.equal((await call("document_read", { id: first })).textHash, priorHash);
    firstDocument.sha256 = sha256(changed);
    saveSelection(cases);
    const updated = replace(initial.vaultRevision);
    assert.equal(updated.exit, 0, JSON.stringify(updated.data));
    assert.equal(updated.data.vaultId, initial.vaultId);
    assert.notEqual(updated.data.vaultRevision, initial.vaultRevision);
    assert.equal(replace(initial.vaultRevision).data.code, "vault-revision-changed");
    assert.equal((await call("case_list")).code, "vault-revision-changed");
    grant(updated.data);
    assert.equal((await call("document_read", { id: first, offset: 19_999, expectedTextHash: priorHash })).code, "document-changed");
    assert.notEqual((await call("document_read", { id: first })).textHash, priorHash);
    if (previous !== current)
        await session(args, password, async previousCall => {
            assert.equal((await previousCall("document_read", { id: first })).originalHash, firstDocument.sha256);
        }, previous);
    const corrupt = readFileSync(vault);
    corrupt[corrupt.length - 1] ^= 1;
    writeFileSync(vault, corrupt);
    grant({ vaultId: initial.vaultId, vaultRevision: sha256(corrupt) });
    assert.equal((await call("document_read", { id: first })).code, "vault-unavailable");
});
assert.equal(readdirSync(root).some(name => name.endsWith(".tmp")), false);
console.log("Private vault OK · encrypted imports · real private/public MCP profiles · case scope and revocation · mixed and image-only PDF · paths and junction · restart · hash-bound update · tampering");
if (previous !== current)
    console.log("Private vault compatibility OK · previous build write/current read · current write/previous build read");

function pdf(...pages) {
    const pageReferences = pages.map((_, index) => (5 + index * 2) + " 0 R").join(" ");
    const stream = content => "<< /Length " + content.length + " >>\nstream\n" + content + "endstream";
    const imageData = "0FF00FF0>\n";
    const objects = [
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [" + pageReferences + "] /Count " + pages.length + " >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        "<< /Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceGray /BitsPerComponent 8 " +
            "/Filter /ASCIIHexDecode /Length " + imageData.length + " >>\nstream\n" + imageData + "endstream",
    ];
    for (const content of pages) {
        const contentsId = objects.length + 2;
        objects.push(
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> " +
                "/XObject << /Scan 4 0 R >> >> /Contents " + contentsId + " 0 R >>",
            stream(content));
    }
    let file = "%PDF-1.4\n";
    const offsets = objects.map((object, index) => {
        const offset = String(file.length).padStart(10, "0");
        file += (index + 1) + " 0 obj\n" + object + "\nendobj\n";
        return offset + " 00000 n \n";
    });
    const size = objects.length + 1;
    return file + "xref\n0 " + size + "\n0000000000 65535 f \n" + offsets.join("") +
        "trailer\n<< /Size " + size + " /Root 1 0 R >>\nstartxref\n" + file.length + "\n%%EOF\n";
}
