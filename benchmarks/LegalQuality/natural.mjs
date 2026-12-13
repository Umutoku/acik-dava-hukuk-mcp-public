import { appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { dataset } from "./dataset.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, file] = process.argv;
writeFileSync(file, "", { flag: "wx" });
// Compare natural plans with curated lookups without a second load on the court lane.
const allowed = new Set(["kanun", "tbmm-teklif", "tbmm-komisyon", "tbmm-tutanak", "gib", "sgk",
    "kvkk-decisions", "competition-decisions", "aym-norm", "aym-individual"]);
const plans = await session(exe, state, [], async call => {
    const jobs = [];
    for (const { id, question, search } of dataset().single) {
        if (!allowed.has(search.source)) continue;
        const { data } = await call("public_source_list", { query: question });
        const target = data.arguments?.searches?.find(s => s.source === search.source);
        if (!target || !target.query || !question.includes(target.query) ||
            target.page !== 1 || Object.keys(target.filters ?? {}).length) continue;
        jobs.push({ id, target, same: search.query === target.query && !Object.keys(search.filters).length });
    }
    return jobs;
});
async function measure(jobs) {
    const approvals = jobs.filter(j => !j.same).flatMap(j => ["--approve-search", JSON.stringify(j.target)]);
    await session(exe, state, approvals, async call => {
        for (const {id, target, same} of jobs) {
            const row = { id, target, same };
            if (!same) {
                const { data, ms, error } = await call("public_search", target);
                Object.assign(row, { ms, status: error ?? data.status, count: data.sources?.length ?? 0,
                    retryAt: data.retryAt });
            }
            appendFileSync(file, JSON.stringify(row) + "\n");
            console.log(id, row.status, row.count);
            if (row.retryAt || /limit|blocked|denied|captcha/i.test(row.status)) break;
            if (!same) await delay(3100);
        }
    });
}
const lanes = Object.values(Object.groupBy(plans, j => j.target.source.split("-")[0]));
async function worker() {
    while (lanes.length) await measure(lanes.shift());
}
await Promise.all([worker(), worker(), worker()]);
