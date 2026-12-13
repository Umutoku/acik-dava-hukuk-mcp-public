import { appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { probes } from "./dataset.mjs";
import { articleMatch } from "./score.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, file] = process.argv;
writeFileSync(file, "", { flag: "wx" });
const articles = probes("articles");
// Each consent session accepts at most 16 search approvals.
while (articles.length) {
    if (!await runGroup(articles.splice(0, 14))) break;
}

async function runGroup(tests) {
    const approve = tests.flatMap(p => ["--approve-search", JSON.stringify(p.search)]);
    return session(exe, state, approve, call => measure(call, tests));
}

async function measure(call, tests) {
    for (const { id, search, terms } of tests) {
        const { data, ms, error } = await call("public_search", search);
        const status = error ?? data.status;
        const row = { id, ms, status, count: data.sources?.length ?? 0,
            rank: articleMatch(search, data, terms) ? 1 : null,
            address: data.article?.address, law: data.sources?.[0]?.esasNo, retryAt: data.retryAt };
        appendFileSync(file, JSON.stringify(row) + "\n");
        console.log(id, status, ms, row.rank);
        if (data.retryAt || /limit|blocked|denied|captcha/i.test(status)) return false;
        await delay(2250);
        if (!["M01", "I03", "V01", "S07", "T03"].includes(id)) continue;
        const check = await call("public_citation_verify", {
            claims: [{ key: id, kind: "statute", identifier: search.query }] });
        const citation = check.data.checks?.[0];
        appendFileSync(file, JSON.stringify({ citation: id, ms: check.ms,
            status: check.error ?? citation?.status, code: citation?.code }) + "\n");
        if (check.data.retryAt || citation?.retryAt || /limit|blocked|denied/i.test(check.error ?? citation?.code)) return false;
        await delay(2250);
    }
    return true;
}
