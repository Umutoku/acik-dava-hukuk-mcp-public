import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, ...selected] = process.argv;
assert.ok(assembly && stateDirectory, "Usage: node test-live-institutions.mjs ASSEMBLY STATE_DIRECTORY [source ...]");
const cases = [
    ["dergipark", "dergipark.org.tr", "1633975", "public_article_metadata", "1633975"],
    ["eurlex", "publications.europa.eu", "32016R0679", "public_eu_legislation_metadata", "32016R0679"],
    ["hudoc-metadata", "hudoc.echr.coe.int", "43835/11 ENG", "public_court_metadata", "43835/11"],
    ["infocuria", "publications.europa.eu", "C-311/18", "public_court_metadata", "C-311/18"],
    ["infocuria", "publications.europa.eu", "ECLI:EU:C:2020:559", "public_court_metadata", "C-311/18"],
    ["hudoc", "hudoc.echr.coe.int", "001-145466", "public_official_preview", "43835/11"],
    ["kvkk", "www.kvkk.gov.tr", "7595/2022-1358", "public_official_preview", "2022/1358"],
    ["competition", "www.rekabet.gov.tr", "86b560e4-d81c-405e-aedb-e61ce96b40f1", "public_official_preview", "24-27/653-272"],
    ["tbmm", "www.tbmm.gov.tr", "f72877bd-e416-037b-e050-007f01005610", "public_official_preview", "6098"],
    ["tcmb-rates", "www.tcmb.gov.tr", "2024-06-28 USD", "public_official_preview", "USD"],
    ["kik-decision-copy", "ekap.kik.gov.tr", "2814c6ad735a7d8bc949edc8ed0e1efa1ec7da8bae1bb66f19de2787d1c5e9c6",
        "public_official_preview", "2026/UM.IV-2866", { date: "2026-11-18", ikn: "2026/1621650" }],
    ["kik-decision-copy", "ekap.kik.gov.tr", "ada813e5f0e86171898d340b59dc847e4ee3799a9f2b046f47d5a6847d6307a3",
        "public_official_preview", "2017/UM.II-2703", { date: "2017-10-04", ikn: "2017/413645", okasCode: "31000000",
            okasDescription: "Elektrikli makine, cihaz, ekipman ve sarf malzemeleri; aydınlatma" }],
].filter(([source, , , , expected]) => selected.length === 0 || selected.includes(source) || selected.includes(`${source}=${expected}`));
assert.ok(cases.length > 0, "No cases selected.");
const server = spawn("dotnet", [
    resolve(assembly), "--state-directory", resolve(stateDirectory),
    ...cases.flatMap(([source, , identifier]) => ["--approve-official", JSON.stringify({ source, identifier })]),
], { stdio: ["pipe", "pipe", "inherit"] });
const exited = once(server, "exit");
const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
const deadline = setTimeout(() => server.kill(), 190_000);
let id = 0;
const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
const previous = new Map();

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
        clientInfo: { name: "official-institutions-check", version: "1" },
    });
    send({ method: "notifications/initialized" });
    for (const [source, host, identifier, name, expected, decision] of cases) {
        const wait = (previous.get(host) ?? 0) + 4100 - Date.now();
        if (wait > 0) await delay(wait);
        const args = name === "public_article_metadata" ? { articleId: identifier }
            : name === "public_eu_legislation_metadata" ? { identifier } : { source, identifier };
        const requestInput = { name, arguments: args };
        const response = await request("tools/call", requestInput);
        previous.set(host, Date.now());
        const result = JSON.parse(response.content[0].text);
        if (response.isError) {
            console.log(JSON.stringify({ source, error: result.code, message: result.message, retryAt: result.retryAt }));
            process.exitCode = 1;
            continue;
        }
        assert.equal(result.document.number, expected, source);
        if (source === "infocuria" && identifier.startsWith("ECLI:")) {
            assert.equal(result.document.ecli, identifier);
            assert.equal(result.document.celex, "62018CJ0311");
        }
        assert.equal(result.networkUsed, true);
        assert.match(result.sha256, /^[a-f0-9]{64}$/);
        assert.equal(Boolean(result.document.preview), ["hudoc", "kvkk", "competition", "kik-decision-copy"].includes(source));
        if (source === "tbmm") {
            assert.equal(result.document.details.gazetteNumber, "27836");
            assert.equal(result.document.details.gazetteDate, "2011-02-04");
        }
        if (source === "tcmb-rates") assert.ok(Number(result.document.details.forexBuying) > 0);
        if (source === "kik-decision-copy") {
            assert.equal(result.document.date, decision.date);
            assert.equal(result.document.details.ikn, decision.ikn);
            assert.equal(result.document.details.reportedOkasCode, decision.okasCode);
            assert.equal(result.document.details.reportedOkasDescription, decision.okasDescription);
            assert.match(result.document.preview, /KARAR\s*:/u);
            assert.equal(result.document.sourceUrl,
                `https://ekap.kik.gov.tr/EKAP/Vatandas/KurulKararGoster.aspx?KararId=${identifier}`);
        }
        const cached = JSON.parse((await request("tools/call", requestInput)).content[0].text);
        assert.equal(cached.networkUsed, false);
        assert.equal(cached.sha256, result.sha256);
        console.log(JSON.stringify({
            source, kind: result.document.kind, number: result.document.number, date: result.document.date,
            ecli: result.document.ecli,
            language: result.document.language, related: result.relatedDocuments?.length ?? 0,
            gazette: source === "tbmm" ? { number: result.document.details.gazetteNumber,
                date: result.document.details.gazetteDate } : undefined,
            ikn: source === "kik-decision-copy" ? result.document.details.ikn : undefined,
            reportedOkasCode: source === "kik-decision-copy" ? result.document.details.reportedOkasCode : undefined,
            reportedOkasDescription: source === "kik-decision-copy" ? result.document.details.reportedOkasDescription : undefined,
            sha256: result.sha256,
            previewCharacters: result.document.preview.length, cachedRepeat: true,
        }));
    }
    server.stdin.end();
    assert.equal((await exited)[0], 0);
} finally {
    clearTimeout(deadline);
    if (server.exitCode === null && server.signalCode === null) server.kill();
}
