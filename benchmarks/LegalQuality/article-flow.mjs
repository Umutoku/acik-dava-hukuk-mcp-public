import assert from "node:assert/strict";
import { appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { original, preview, digest } from "./frozen.mjs";
import { assess } from "./probe-ranks.mjs";
import { session } from "./stdio.mjs";

// Run without output first. Review the actual searches before passing the printed digest.
const [, , exe, state, output, approval] = process.argv;
const plans = await session(exe, state, [], async call => {
    const result = [];
    for (const question of original.single.filter(q => q.search.source === "kanun" && /^\d+ madde \d+$/.test(q.search.query))) {
        const { id, searches } = await preview(call, question);
        assert.equal(searches.length, 1, id);
        const [request] = searches;
        assert.equal(request.source, "kanun");
        assert.equal(request.page, 1);
        result.push({ id, request });
    }
    return result;
});
assert.equal(plans.length, 42);
const fingerprint = digest(plans);
if (!output) {
    for (const { id, request } of plans) console.log(id, request.filters.lawNumber ?? "-", request.query);
    console.log(fingerprint);
    process.exit(0);
}
assert.equal(approval, fingerprint);
writeFileSync(output, "", {flag:"wx"});
for (const { id, request } of plans) {
    if (id !== plans[0].id) await pause(4300);
    const { data, error, ms } = await session(exe, state, ["--approve-search", JSON.stringify(request)],
        call => call("public_search_batch", {searches:[request], maxPages:1}));
    const run = data.runs?.[0];
    const status = error ?? run?.status ?? "unknown";
    const cards = data.cards ?? [];
    const { rank, observable } = assess(id, data);
    const row = { id, fingerprint, request, status, ms, count:cards.length, rank, observable,
        first:cards[0]?.document.details?.article ?? run?.article?.address, cached:run?.cached,
        retryAt:run?.retryAt };
    appendFileSync(output, JSON.stringify(row) + "\n");
    console.log(id, status, rank, cards.length);
    if (row.retryAt || /blocked|captcha|limited|denied|unavailable/.test(status)) break;
}
