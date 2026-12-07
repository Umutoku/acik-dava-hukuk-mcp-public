import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { once } from "node:events";
import { mkdtempSync, rmdirSync, unlinkSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { createInterface } from "node:readline";

assert.ok(process.argv[2], "Usage: node test-local-search.mjs ASSEMBLY");
const assembly = resolve(process.argv[2]);
const fixture = mkdtempSync(join(tmpdir(), "hukuk-mcp-local-index-"));
const publicPath = join(fixture, "public.json");
const privatePath = join(fixture, "private.json");
const publicFile = join(fixture, "public.txt");
const privateFile = join(fixture, "private.md");
const publicPdf = join(fixture, "karar.pdf");
const publicText = "Görev ve gecikme işlerinin değerlendirilmesi.";
const privateText = "Görev, özelbelgeornek ve dosya notu.";
const grant = (id, path, sourceLabel, text, sourceUrl) => ({
    id, path, title: id, sourceLabel, sha256: createHash("sha256").update(text).digest("hex"), sourceUrl,
});
const publicGrant = grant("kamu-1", "public.txt", "Kamu kaynağı", publicText, "https://www.mevzuat.gov.tr/");
const privateGrant = grant("ozel-1", "private.md", "Özel dosya", privateText);
const pdf = singlePagePdf();
const pdfGrant = grant("kamu-pdf", "karar.pdf", "Kamu PDF", pdf);
const manifest = (path, scope, documents) => writeFileSync(path, JSON.stringify({ scope, documents }));
writeFileSync(publicFile, publicText);
writeFileSync(privateFile, privateText);
writeFileSync(publicPdf, pdf);
manifest(publicPath, "public", [publicGrant, pdfGrant]);
manifest(privatePath, "private", [privateGrant]);

const server = spawn("dotnet", [assembly, "--public-index-manifest", publicPath], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const timeout = setTimeout(() => server.kill(), 15_000);
const messages = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
let requestId = 0;

async function request(method, params) {
    const id = ++requestId;
    send({ id, method, params });
    const message = await messages.next();
    assert.equal(message.done, false);
    const reply = JSON.parse(message.value);
    assert.equal(reply.id, id);
    assert.ok(reply.result, message.value);
    return reply.result;
}

async function call(args) {
    const reply = await request("tools/call", { name: "public_local_search", arguments: args });
    return { ...JSON.parse(reply.content[0].text), error: reply.isError === true };
}

function privateSearch(query, path = privatePath, mode = "lexical") {
    const child = spawnSync("dotnet", [assembly, "private-local-search", path], {
        input: JSON.stringify({ query, mode }), encoding: "utf8", timeout: 5000,
    });
    assert.ifError(child.error);
    return { status: child.status, output: JSON.parse(child.stdout || child.stderr) };
}

function singlePagePdf() {
    const stream = "BT /F1 12 Tf 24 700 Td (mahkeme karari) Tj ET\n";
    const objects = [
        "<< /Type /Catalog /Pages 2 0 R >>",
        "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
        "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        "<< /Length " + stream.length + " >>\nstream\n" + stream + "endstream",
    ];
    let file = "%PDF-1.4\n";
    const offsets = objects.map((object, index) => {
        const offset = String(file.length).padStart(10, "0");
        file += (index + 1) + " 0 obj\n" + object + "\nendobj\n";
        return offset + " 00000 n \n";
    });
    return file + "xref\n0 6\n0000000000 65535 f \n" + offsets.join("") +
        "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" + file.length + "\n%%EOF\n";
}

try {
    await request("initialize", {
        protocolVersion: "2025-11-25", capabilities: {}, clientInfo: { name: "local-index-check", version: "1" },
    });
    send({ method: "notifications/initialized" });
    const before = await call({ query: "görev", sourceLabel: publicGrant.sourceLabel });
    assert.equal(before.error, false);
    assert.equal(before.modelEnabled, false);
    assert.deepEqual(before.hits.map(hit => [hit.id, hit.sourceLabel, hit.sourceUrl, hit.sha256]),
        [[publicGrant.id, publicGrant.sourceLabel, publicGrant.sourceUrl, publicGrant.sha256]]);
    assert.deepEqual((await call({ query: "özelbelgeornek" })).hits, []);
    const pdfResult = await call({ query: "mahkeme kararı", sourceLabel: pdfGrant.sourceLabel });
    assert.equal(pdfResult.hits[0].id, pdfGrant.id);
    assert.match(pdfResult.hits[0].passage, /\[Sayfa 1\].*mahkeme karari/s);
    const vector = await call({ query: "değerlendirilme", mode: "vector" });
    assert.equal(vector.hits[0].id, publicGrant.id);
    assert.equal(vector.modelEnabled, false);
    assert.equal(vector.vectorMethod, "character-trigram-cosine");
    assert.deepEqual((await call({ query: "değerlendirilme" })).hits, []);

    const local = privateSearch("görev");
    assert.equal(local.status, 0);
    assert.equal(local.output.scope, "private");
    assert.equal(local.output.modelEnabled, false);
    assert.deepEqual(local.output.hits.map(hit => [hit.id, hit.sourceLabel]), [[privateGrant.id, privateGrant.sourceLabel]]);
    assert.equal(privateSearch("özelbelgeorne", privatePath, "vector").output.hits[0].id, privateGrant.id);
    assert.equal(privateSearch("görev", publicPath).output.code, "local-approval-unavailable");

    manifest(publicPath, "public", []);
    assert.deepEqual((await call({ query: "görev" })).hits, []);
    assert.deepEqual((await call({ query: "değerlendirilme", mode: "vector" })).hits, []);
    manifest(publicPath, "private", [privateGrant]);
    assert.equal((await call({ query: "görev" })).code, "local-approval-unavailable");

    manifest(privatePath, "private", []);
    assert.deepEqual(privateSearch("görev").output.hits, []);
    server.stdin.end();
    assert.equal((await exited)[0], 0);
    console.log("Local search stdio/CLI OK · no model · scoped grants · revoked public index in same session · private CLI isolated");
} finally {
    clearTimeout(timeout);
    if (server.exitCode === null && server.signalCode === null) {
        server.kill();
        await exited;
    }
    for (const path of [publicPath, privatePath, publicFile, privateFile, publicPdf]) unlinkSync(path);
    rmdirSync(fixture);
}
