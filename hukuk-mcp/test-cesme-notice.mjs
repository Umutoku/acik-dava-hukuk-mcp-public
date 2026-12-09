import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";

const [, , assembly, saleCapture, leaseCapture] = process.argv;
assert.ok(assembly && Boolean(saleCapture) === Boolean(leaseCapture),
    "Usage: node test-cesme-notice.mjs ASSEMBLY [SAVED_SALE_HTML SAVED_LEASE_HTML]");
const official = "https://www.cesme.bel.tr/Tenders/Details/";
const fixture = mkdtempSync(join(tmpdir(), "hukuk-cesme-"));

function notice(id, date, body) {
    return `<!doctype html><html lang="tr"><head><meta charset="utf-8">
        <link rel="canonical" href="${official}${id}"></head><body><article class="post"><div class="post-content">
        <h4>ÇEŞME BELEDİYE BAŞKANLIĞINDAN İLAN</h4><h6>Birim: Emlak ve İstimlak Müdürlüğü</h6>
        <h6>İhale Durumu: İHALE</h6><h6>İhale Tarihi: ${date}</h6>${body}</div></article></body></html>`;
}

const sale = notice("1054", "17.12.2026", `<p>2886 sayılı Kanunun 35/a maddesi gereğince satışı yapılacaktır.</p>
    <table><tr><th>Mahalle</th><th>İhale Tarihi ve Saati</th></tr>
    <tr><td>Sentetik</td><td>17.12.2026 Saat: 15:00</td></tr></table>`);
const lease = notice("1052", "10.12.2026", `<p>2886 sayılı Kanunun 45. maddesi gereği kiraya verilmesine ilişkin ihale ilanıdır.</p>
    <p>3- İhale 10.12.2026 tarihinde, Perşembe günü, saat:14:30’da yapılacaktır.</p>
    <p>4- İhaleye katılmak isteyenlerin ihale gün ve saatine kadar;</p>`);

function run(id, html, source = official + id) {
    const path = join(fixture, id + ".html");
    writeFileSync(path, html);
    const result = spawnSync("dotnet", [resolve(assembly), "cesme-tender-notice-preview",
        "--approve-html", path, "--source-url", source], { encoding: "utf8", timeout: 10_000 });
    assert.ifError(result.error);
    return { value: JSON.parse(result.stdout || result.stderr), code: result.status };
}

function verify(id, html, kind, auction, documentDeadline) {
    const { code, value } = run(id, html);
    assert.equal(code, 0, value.message);
    assert.equal(value.networkRequested, false);
    assert.equal(value.issuer, "Çeşme Belediyesi");
    assert.equal(value.noticeId, id);
    assert.equal(value.noticeKind, kind);
    assert.equal(value.auctionLocal, auction);
    assert.equal(value.documentDeadlineLocal, documentDeadline);
    assert.equal(value.documentDeadlineEvidence, documentDeadline ? "clause-4-auction-time" : null);
    assert.equal(value.sha256, createHash("sha256").update(html).digest("hex"));
    assert.equal(value.submissionDeadlineLocal, undefined, "Document submission cannot turn into a last bid deadline.");
}

try {
    verify("1054", sale, "asset-sale", "2026-12-17T15:00:00", null);
    verify("1052", lease, "asset-lease", "2026-12-10T14:30:00", "2026-12-10T14:30:00");
    assert.deepEqual(run("1054", sale, official + "1054?x=1").value.code, "invalid-parameters");
    assert.deepEqual(run("1054", sale, "https://cesme.example/Tenders/Details/1054").value.code, "invalid-parameters");
    assert.equal(run("1054", sale.replace(official + "1054", official + "1052")).value.code, "source-changed");
    assert.equal(run("1054", sale.replace("İhale Tarihi: 17.12.2026", "İhale Tarihi: 18.12.2026")).value.code, "source-changed");
    const conflict = lease.replace("</article>", "</article><p>3- İhale 10.12.2026 tarihinde saat:13:00’da</p>");
    assert.equal(run("1052", conflict).value.auctionLocal, "2026-12-10T14:30:00", "Text outside the notice cannot affect dates.");
    const conflictInside = lease.replace("</div>", "<p>3- İhale 10.12.2026 tarihinde saat:13:00’da</p></div>");
    assert.equal(run("1052", conflictInside).value.code, "source-changed");
    if (saleCapture) {
        verify("1054", readFileSync(saleCapture), "asset-sale", "2026-12-17T15:00:00", null);
        verify("1052", readFileSync(leaseCapture), "asset-lease", "2026-12-10T14:30:00", "2026-12-10T14:30:00");
    }
    console.log("Çeşme notices OK · sale vs lease · auction and document deadline · canonical identity · zero HTTP");
} finally {
    rmSync(fixture, { recursive: true, force: true });
}
