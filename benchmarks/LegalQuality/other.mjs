import { appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { probes } from "./dataset.mjs";
import { hit } from "./institution-hit.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, file] = process.argv;
writeFileSync(file, "", { flag: "wx" });

async function group(tests) {
    const approval = tests.flatMap(p => ["--approve-search", JSON.stringify(p.search)]);
    await session(exe, state, approval, async call => {
        for (const test of tests) {
            const { data, error, ms } = await call("public_search", test.search);
            const records = data.sources ?? [];
            const index = records.slice(0, 3).findIndex(r => hit(test, r));
            const status = error ?? data.status;
            const row = { id: test.id, status, ms, count: records.length, retryAt: data.retryAt,
                rank: index < 0 ? null : index + 1,
                excerpt: records.slice(0, 3).some(r => !!(r.text || r.details?.excerpt)) };
            appendFileSync(file, JSON.stringify(row) + "\n");
            console.log(test.id, status, row.count, row.rank);
            if (row.retryAt || /limit|captcha|blocked|denied/i.test(status)) break;
            if (test !== tests.at(-1)) await delay(4300);
        }
    });
}
const groups = Object.values(Object.groupBy(probes("other"), p => {
    const source = p.search.source;
    if (source === "ekap-tenders" || source === "kik-decisions") return "edevlet";
    return source.split("-")[0];
}));
async function worker() {
    while (groups.length) {
        const tests = groups.shift();
        try { await group(tests); }
        catch (error) { console.error(tests[0].id, error.message); process.exitCode = 1; }
    }
}
await Promise.all(Array.from({ length: 4 }, worker));
