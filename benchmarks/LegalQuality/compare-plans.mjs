import assert from "node:assert/strict";
import { readFileSync, writeFileSync } from "node:fs";
import { dataset } from "./dataset.mjs";
import { routing } from "./metrics.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, baseline, output] = process.argv;
const before = JSON.parse(readFileSync(baseline, "utf8")).questions;
const { all } = dataset();
const rows = [];
await session(exe, state, [], async call => {
    for (const { id, question } of all) {
        const previous = before.find(p => p.id === id);
        assert.equal(question, previous.question);
        const { data, error } = await call("public_source_list", { query: question });
        assert.equal(error, null, id);
        assert.equal(data.networkRequested, false);
        const sources = data.candidates.map(c=>c.source);
        const searches = data.arguments?.searches ?? [];
        const targets = previous.targets;
        const covered = routing(targets, sources).all;
        const ready = routing(targets, searches.map(s=>s.source)).all;
        const pending = data.candidates.filter(c => !c.nextArguments)
            .map(c => ({source:c.source, reason:c.scopeWarning ?? c.requiredInput, mode:c.mode}));
        let approval;
        if (searches.length) {
            const result = await call("public_search_batch", data.arguments);
            const blocked = result.data.runs?.length === searches.length &&
                result.data.runs.every(r => r.status === "needs-review" && !r.returned);
            approval = blocked ? "needs-review" : result.error ?? result.data.status;
            assert.ok(["needs-review","manual-source"].includes(approval), id+" "+approval);
        }
        rows.push({id, question, targets, sources, searches, pending, approval, covered, ready,
            wasCovered: previous.route.all, wasReady: previous.actionable });
    }
});
writeFileSync(output, JSON.stringify(rows,null,2));
for (const key of ["covered","ready"]) {
    const oldKey = key === "covered" ? "wasCovered" : "wasReady";
    console.log(key, rows.filter(r=>r[oldKey]).length, "=>", rows.filter(r=>r[key]).length,
        "lost", rows.filter(r=>r[oldKey]&&!r[key]).map(r=>r.id).join(","),
        "missing",rows.filter(r=>!r[key]).map(r=>r.id).join(","));
}
console.log("No approval",rows.filter(r=>r.approval==="needs-review").length);
