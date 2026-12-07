import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, unlinkSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

assert.ok(process.argv[2], "Usage: node test-quotes.mjs ASSEMBLY_OR_EXE");
const app = resolve(process.argv[2]);
const executable = /\.dll$/i.test(app) ? "dotnet" : app;
const prefix = executable === "dotnet" ? [app] : [];
const env = { ...process.env, ACIK_DAVA_VAULT_PASSWORD: "synthetic quote vault passphrase" };
const root = mkdtempSync(join(tmpdir(), "hukuk-mcp-quotes-"));
const folder = join(root, "folder");
mkdirSync(folder);
const vault = join(root, "test.advault"), importPath = join(root, "import.json");
const selectionPath = join(root, "quotes.json"), localPath = join(root, "local.json"), externalPath = join(root, "external.json");
const documentId = "1".repeat(32), caseId = "a".repeat(32);
const name = "Sentetik karar";
const before = "GIZLI-ON-KISIM\n";
const quote = "İzinli 🙂 sentetik alıntı.";
const after = "\nGIZLI-SON-KISIM";
const source = before + quote + after;
const sha256 = text => createHash("sha256").update(text).digest("hex");
const hash = sha256(source);
function saveImport(text) {
    writeFileSync(join(folder, "record.txt"), text);
    writeFileSync(importPath, JSON.stringify({ cases: [{ id: caseId, title: "Sentetik dosya", folder,
        documents: [{ id: documentId, title: name, path: "record.txt", sha256: sha256(text) }] }] }));
}
saveImport(source);
const range = { documentId, expectedTextHash: hash, start: before.length, length: quote.length };
const local = { recipient: "sentetik yerel istemci", mode: "local", quotes: [range] };
const external = { recipient: "sentetik dış sağlayıcı / model", mode: "external-model", quotes: [range] };

function admin(...args) {
    const child = spawnSync(executable, [...prefix, ...args], { env, encoding: "utf8", timeout: 12_000 });
    assert.ifError(child.error);
    return { status: child.status, data: JSON.parse(child.stdout || child.stderr) };
}
const setSelection = selection => writeFileSync(selectionPath, JSON.stringify(selection));
const preview = () => admin("private-quotes-preview", vault, selectionPath);
const approve = (path, digest, consent) => admin("private-quotes-approve", vault, selectionPath, path, digest, consent);
const created = admin("private-vault-create", vault, importPath);
assert.equal(created.status, 0, JSON.stringify(created.data));

setSelection({ ...local, quotes: [{ ...range, length: range.length + 1 }] });
assert.equal(preview().data.code, "invalid-parameters");
setSelection({ ...local, quotes: [{ ...range, expectedTextHash: "0".repeat(64) }] });
assert.equal(preview().data.code, "needs-review");
setSelection(local);
const pr = preview();
assert.equal(pr.status, 0, JSON.stringify(pr.data));
assert.equal(pr.data.preview.quotes[0].text, quote);
assert.equal(pr.data.preview.quotes[0].number, 2);
assert.doesNotMatch(JSON.stringify(pr.data), /GIZLI|connectionId|quoteId|signature/);
assert.equal(approve(localPath, "0".repeat(64), "--approve-local-quotes").data.code, "needs-review");
assert.equal(existsSync(localPath), false);
const localApproval = approve(localPath, pr.data.previewSha256, "--approve-local-quotes");
assert.equal(localApproval.status, 0, JSON.stringify(localApproval.data));
assert.match(localApproval.data.connectionId, /^[a-f0-9]{32}$/);
assert.equal(approve(localPath, pr.data.previewSha256, "--approve-local-quotes").data.code, "quote-approval-write-failed");

setSelection(external);
const px = preview();
assert.equal(px.status, 0, JSON.stringify(px.data));
assert.notEqual(px.data.previewSha256, pr.data.previewSha256);
assert.equal(approve(externalPath, px.data.previewSha256, "--approve-local-quotes").data.code, "needs-review");
assert.equal(approve(externalPath, pr.data.previewSha256, "--approve-external-model").data.code, "needs-review");
assert.equal(existsSync(externalPath), false);
const exportApproval = approve(externalPath, px.data.previewSha256, "--approve-external-model");
assert.equal(exportApproval.status, 0, JSON.stringify(exportApproval.data));
const externalGrant = readFileSync(externalPath, "utf8");
const localGrant = readFileSync(localPath, "utf8");
const copiedGrant = join(root, "copied.json");
writeFileSync(copiedGrant, externalGrant);
for (const signed of [externalGrant, localGrant]) {
    assert.doesNotMatch(signed, /GIZLI|sentetik alıntı|"text"\s*:/);
    assert.match(JSON.parse(signed).signature, /^[a-f0-9]{64}$/);
}
const externalQuoteId = JSON.parse(externalGrant).grant.quotes[0].quoteId;
const localQuoteId = JSON.parse(localGrant).grant.quotes[0].quoteId;
assert.notEqual(externalQuoteId, localQuoteId);
const launch = (path, grant, allow = false) => ["private-quotes-mcp", vault, path,
    "--quote-connection", grant.connectionId, "--quote-recipient", grant.recipient,
    ...(allow ? ["--allow-external-model-output"] : [])];
const library = JSON.parse(readFileSync(new URL("../mcp-arac-sozlesmeleri.json", import.meta.url), "utf8"));

async function session(args, check) {
    const server = spawn(executable, [...prefix, ...args], { env, stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const timeout = setTimeout(() => server.kill(), 25_000);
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
            clientInfo: { name: "untrusted-client-metadata", version: "1" } });
        send({ method: "notifications/initialized" });
        await check(async (name, input = {}) => {
            const response = await request("tools/call", { name, arguments: input });
            return JSON.parse(response.content[0].text);
        }, request);
        server.stdin.end();
        assert.equal((await exited)[0], 0);
    } finally {
        clearTimeout(timeout);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

await session([], async call => {
    assert.equal((await call("quote_list")).code, "invalid-tool");
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).code, "invalid-tool");
});
await session(launch(localPath, localApproval.data), async (call, request) => {
    const { tools } = await request("tools/list");
    assert.deepEqual(tools.map(tool => tool.name), ["quote_list", "quote_read"]);
    for (const tool of tools) assert.deepEqual(tool.inputSchema, library.find(item => item.name === tool.name).inputSchema);
    const listed = await call("quote_list");
    assert.deepEqual(listed.quotes, [{ quoteId: localQuoteId, name, number: 2, page: null, start: range.start, length: range.length, available: true }]);
    assert.doesNotMatch(JSON.stringify(listed), /GIZLI|sentetik alıntı|connectionId/);
    const text = await call("quote_read", { quoteId: localQuoteId });
    assert.equal(text.source.text, quote);
    assert.equal(text.source.originalHash, hash);
    assert.equal(text.source.textHash, hash);
    assert.equal(text.source.number, 2);
    assert.equal(text.fullDocumentAccess, false);
    assert.equal((await call("quote_read", { quoteId: "f".repeat(32) })).code, "needs-review");
    assert.equal((await call("quote_read", { quoteId: localQuoteId, approveExternalModel: true })).code, "invalid-parameters");
    assert.equal((await call("document_read", { id: documentId })).code, "invalid-tool");
});
for (const [path, launchGrant, flag] of [
    [externalPath, exportApproval.data, false],
    [localPath, localApproval.data, true],
    [externalPath, { ...exportApproval.data, connectionId: "f".repeat(32) }, true],
    [externalPath, { ...exportApproval.data, recipient: "farklı alıcı" }, true],
    [copiedGrant, exportApproval.data, true],
]) await session(launch(path, launchGrant, flag), async call => {
    assert.equal((await call("quote_list")).code, "needs-review");
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).code, "needs-review");
});

await session(launch(externalPath, exportApproval.data, true), async call => {
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).source.text, quote);
    const forged = JSON.parse(externalGrant);
    forged.grant.quotes[0].start = 0;
    writeFileSync(externalPath, JSON.stringify(forged));
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).code, "needs-review");
    unlinkSync(externalPath);
    assert.equal((await call("quote_list")).code, "needs-review");
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).code, "needs-review");
});
await session(launch(externalPath, exportApproval.data, true), async call => {
    assert.equal((await call("quote_read", { quoteId: externalQuoteId })).code, "needs-review");
});
await session(launch(localPath, localApproval.data), async call => {
    assert.equal((await call("quote_read", { quoteId: localQuoteId })).source.text, quote);
    saveImport(source + "\nYeni sürüm satırı.");
    const changed = admin("private-vault-replace", vault, importPath, created.data.vaultRevision);
    assert.equal(changed.status, 0, JSON.stringify(changed.data));
    assert.equal((await call("quote_read", { quoteId: localQuoteId })).code, "vault-revision-changed");
});
assert.equal(readdirSync(root).some(filename => filename.endsWith(".tmp")), false);
console.log("Quotes OK · distinct local and external consent · recipient and connection · signed selection · revocation and restart · vault revision");
