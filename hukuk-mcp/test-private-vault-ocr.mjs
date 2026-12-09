import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

const [, , appPath, enginePath, languagePath, imagePath] = process.argv;
assert.ok(appPath && enginePath && languagePath && imagePath,
    "Usage: node test-private-vault-ocr.mjs ASSEMBLY_OR_EXE TESSERACT TUR_TRAINEDDATA SYNTHETIC_JPEG_1680x500");

const app = resolve(appPath);
const prefix = /\.dll$/iu.test(app) ? [app] : [];
const command = prefix.length ? "dotnet" : app;
const options = { env: { ...process.env, ACIK_DAVA_VAULT_PASSWORD: "synthetic OCR vault password 2026" } };
const root = mkdtempSync(join(tmpdir(), "hukuk-mcp-local-ocr-"));
const documents = join(root, "documents");
mkdirSync(documents);
const file = join(documents, "scan.pdf");
const obscuredFile = join(documents, "obscured.pdf");
const vault = join(root, "scan.advault");
const selection = join(root, "selection.json");
const scope = join(root, "scope.json");
const approval = join(root, "ocr.json");
const caseId = "a".repeat(32);
const documentId = "b".repeat(32);
const obscuredId = "c".repeat(32);
const engine = resolve(enginePath);
const model = resolve(languagePath);
const sha = bytes => createHash("sha256").update(bytes).digest("hex");
const jpeg = readFileSync(resolve(imagePath));
const pdf = mixedPdf(jpeg);
const obscured = mixedPdf(jpeg, true);
writeFileSync(file, pdf);
writeFileSync(obscuredFile, obscured);
writeFileSync(selection, JSON.stringify({ cases: [{ id: caseId, title: "Sentetik", folder: documents,
    documents: [{ id: documentId, title: "Yerel tarama", path: "scan.pdf", sha256: sha(pdf) },
        { id: obscuredId, title: "Üzeri kapatılan tarama", path: "obscured.pdf", sha256: sha(obscured) }] }] }));
const admin = args => spawnSync(command, [...prefix, ...args], { ...options, encoding: "utf8", timeout: 15_000 });
const saved = admin(["private-vault-create", vault, selection]);
assert.equal(saved.status, 0, saved.stderr || String(saved.error));
const savedScope = { ...JSON.parse(saved.stdout), caseIds: [caseId] };
writeFileSync(scope, JSON.stringify(savedScope));
const approvedEngine = { enginePath: engine, engineSha256: sha(readFileSync(engine)),
    turkishModelPath: model, turkishModelSha256: sha(readFileSync(model)) };
const localArgs = ["private-vault-mcp", vault, "--private-vault-scope", scope, "--approve-private-mcp-output"];
const ocrArgs = [...localArgs, "--private-vault-ocr", approval];
writeFileSync(approval, JSON.stringify({ ...approvedEngine, turkishModelSha256: "0".repeat(64) }));
const bad = admin(ocrArgs);
assert.equal(bad.status, 2, bad.stdout || bad.stderr);
assert.equal(JSON.parse(bad.stderr).code, "local-ocr-unavailable");
assert.doesNotMatch(bad.stderr, /traineddata|scan\.pdf/u);
writeFileSync(approval, JSON.stringify(approvedEngine));
const before = readdirSync(root).sort();
await session(localArgs, async call => {
    const result = await call("document_read", { id: documentId });
    assert.equal(result.extractor, "pdf-text");
    assert.equal(result.status, "partial");
    assert.ok(!result.text.includes("GÜVENLİĞİ"));
});
await session(ocrArgs, async call => {
    writeFileSync(scope, JSON.stringify({ ...savedScope, caseIds: [] }));
    assert.equal((await call("document_read", { id: documentId })).code, "needs-review");
    writeFileSync(scope, JSON.stringify(savedScope));
    const record = await call("document_read", { id: documentId });
    assert.equal(record.extractor, "pdf-text+ocr", JSON.stringify(record));
    assert.equal(record.status, "ready");
    assert.equal(record.originalHash, sha(pdf));
    assert.match(record.text, /mahkeme karari/u);
    assert.match(record.text, /AÇIK DAVA SENTETİK BELGE/u);
    assert.match(record.text, /İŞ SAĞLIĞI VE GÜVENLİĞİ/u);
    assert.deepEqual(record.passages.map(({ page, method }) => [page, method]), [[1, "pdf-text"], [2, "pdf-ocr"]]);
    const ocrPassage = record.passages[1];
    assert.match(record.text.slice(ocrPassage.start, ocrPassage.start + ocrPassage.length), /GÜVENLİĞİ/u);
    const search = await call("document_search", { query: "iş sağlığı güvenliği" });
    assert.deepEqual(search.map(entry => [entry.id, entry.textHash]), [[documentId, record.textHash]]);
    const redacted = await call("document_read", { id: obscuredId });
    assert.equal(redacted.extractor, "pdf-text");
    assert.equal(redacted.status, "partial");
    assert.doesNotMatch(redacted.text, /GÜVENLİĞİ/u);
    writeFileSync(scope, JSON.stringify({ ...savedScope, caseIds: [] }));
    assert.equal((await call("document_read", { id: documentId })).code, "needs-review");
    assert.deepEqual(await call("document_search", { query: "iş sağlığı güvenliği" }), []);
});
assert.deepEqual(readdirSync(root).sort(), before);
assert.deepEqual(readdirSync(documents).sort(), ["obscured.pdf", "scan.pdf"]);
console.log("Local OCR MCP OK · Turkish text · physical page · explicit hash approval · overlays skipped · grant and revocation · no private output files");

async function session(args, verify) {
    const child = spawn(command, [...prefix, ...args], { ...options, stdio: ["pipe", "pipe", "inherit"] });
    const exit = once(child, "exit");
    const lines = createInterface({ input: child.stdout })[Symbol.asyncIterator]();
    let id = 0;
    const deadline = setTimeout(() => child.kill(), 45_000);
    const send = message => child.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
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
            clientInfo: { name: "local-ocr-check", version: "1" } });
        send({ method: "notifications/initialized" });
        await verify(async (name, arguments_) => JSON.parse(
            (await request("tools/call", { name, arguments: arguments_ })).content[0].text));
        child.stdin.end();
        assert.equal((await exit)[0], 0);
    } finally {
        clearTimeout(deadline);
        if (child.exitCode === null && child.signalCode === null) child.kill();
    }
}

function mixedPdf(jpeg, obscured = false) {
    const chunks = [Buffer.from("%PDF-1.4\n")];
    const offsets = [0];
    const add = (id, ...body) => {
        offsets[id] = chunks.reduce((size, chunk) => size + chunk.length, 0);
        chunks.push(Buffer.from(`${id} 0 obj\n`), ...body.map(item => Buffer.from(item)), Buffer.from("\nendobj\n"));
    };
    const addStream = (id, text) => add(id, `<< /Length ${Buffer.byteLength(text)} >>\nstream\n`, text, "endstream");
    add(1, "<< /Type /Catalog /Pages 2 0 R >>");
    add(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>");
    add(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 840 250] /Resources << /Font << /F1 5 0 R >> >> /Contents 6 0 R >>");
    add(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 840 250] /Resources << /XObject << /Scan 7 0 R >> >> /Contents 8 0 R >>");
    add(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
    addStream(6, "BT /F1 12 Tf 24 100 Td (mahkeme karari) Tj ET\n");
    add(7, `<< /Type /XObject /Subtype /Image /Width 1680 /Height 500 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length ${jpeg.length} >>\nstream\n`, jpeg, "\nendstream");
    addStream(8, "q\n840 0 0 250 0 0 cm\n/Scan Do\nQ\n" +
        (obscured ? "0 g\n0 0 840 250 re f\n" : ""));
    const xref = chunks.reduce((size, chunk) => size + chunk.length, 0);
    const entries = offsets.slice(1).map(offset => `${String(offset).padStart(10, "0")} 00000 n \n`).join("");
    chunks.push(Buffer.from(`xref\n0 9\n0000000000 65535 f \n${entries}trailer\n<< /Size 9 /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`));
    return Buffer.concat(chunks);
}
