import assert from "node:assert/strict";
import { writeFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { session } from "./stdio.mjs";
import { original, preview } from "./frozen.mjs";

const [, , exe, state, output] = process.argv;
const tests = [
    ["I06", "itirazen şikâyet", "4734", "madde 54"],
    ["X09", "indirim", "3065", "madde 29"]
];
const rows = [];
for (const [id, query, lawNumber, expected] of tests) {
    const question = original.all.find(t => t.id === id);
    const plan = await session(exe, state, [], call => preview(call, question));
    const request = plan.searches.find(s => s.source === "kanun");
    assert.deepEqual(request, { source: "kanun", query, page: 1, filters: { searchIn: "content", lawNumber } });
    if (!output) continue;
    if (rows.length) await pause(5000);
    const { data, error, ms } = await session(exe, state, ["--approve-search", JSON.stringify(request)],
        call => call("public_search_batch", { searches: [request], maxPages: 1 }));
    const run = data.runs?.[0];
    const cards = data.cards ?? [];
    const rank = cards.findIndex(c => c.document.esasNo === lawNumber && c.document.details?.article === expected) + 1;
    assert.ok(cards.every(c => !c.document.text && /^[a-f0-9]{64}$/.test(c.document.details?.articleSha256)));
    const row = { id, status: error ?? run?.status, ms, count: cards.length, expected, rank: rank || null, retryAt: run?.retryAt };
    console.log(row);
    rows.push(row);
    if (row.retryAt || error || /blocked|captcha|limited|denied/.test(row.status)) break;
}
if (output) {
    writeFileSync(output, JSON.stringify(rows, null, 2), { flag: "wx" });
    assert.equal(rows.length, tests.length);
    assert.ok(rows.every(row => row.status === "ok" && row.rank > 0));
}
