import { appendFileSync, existsSync, readFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { probes } from "./dataset.mjs";
import { matches } from "./score.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, file] = process.argv;
const pause = () => delay(9100);
const stopped = row => row.retryAt || /limit|blocked|denied|captcha/i.test(row.status);

async function measure({ id, search, terms }) {
    const args = { searches: [search], maxPages: 1 };
    const approval = ["--approve-search", JSON.stringify(search)];
    const first = await session(exe, state, approval, call => call("public_search_batch", args));
    const run = first.data.runs?.[0];
    const cards = first.data.cards ?? [];
    const row = { id, ms: first.ms, count: cards.length, status: first.error ?? run?.code ??
        run?.status ?? first.data.status, retryAt: run?.retryAt ?? first.data.retryAt, rank: null, reads: [] };
    const ids = cards.slice(0, 3).map(c => c.document.id)
        .filter(key => /^(bedesten|uyap-emsal|danistay-portal):\d{1,20}$/.test(key));
    if (!ids.length || stopped(row)) return row;
    await pause();
    // Read only previously exposed public keys. Reconfirm the search in the new consent session.
    await session(exe, state, [...approval, ...ids.flatMap(key => ["--approve-read", key])], async call => {
        const repeat = await call("public_search_batch", args);
        row.repeatMs = repeat.ms;
        if (!repeat.data.cards?.length) {
            row.status = repeat.error ?? repeat.data.runs?.[0]?.status ?? "not-repeated";
            row.retryAt = repeat.data.runs?.[0]?.retryAt ?? repeat.data.retryAt;
            return;
        }
        for (const key of ids) {
            const card = repeat.data.cards.find(c => c.document.id === key)?.document;
            if (!card) continue;
            await pause();
            const read = await call("public_read", { id: key, offset: 0 });
            const data = read.data;
            const rank = cards.findIndex(c => c.document.id === key) + 1;
            const valid = !read.error && data.source?.id === key && data.source?.kararNo === card.kararNo &&
                data.source?.esasNo === card.esasNo && !!data.source?.sha256 && !!data.text;
            row.reads.push({ rank, key, ms: read.ms, valid, code: read.error,
                state: data.source?.state ?? "metadata", citationIssue: data.citationIssue });
            if (read.error === "identity-unverified" && !data.retryAt) {
                if (data.text || data.source || data.citationVerifyArguments) throw Error("Unverified decision disclosed");
                row.status = "partial";
                continue;
            }
            if (read.error) {
                row.status = read.error;
                row.retryAt = data.retryAt;
                break;
            }
            if (!valid) continue;
            const claim = data.citationVerifyArguments?.claims?.[0];
            if (rank === 1 && claim) {
                for (const negative of [false, true]) {
                    const test = negative ? { ...claim, kararNo: "2999/999999" } : claim;
                    const check = await call("public_citation_verify", { claims: [test] });
                    const result = check.data.checks?.[0];
                    row.checks ??= [];
                    row.checks.push({ citation: id, negative, ms: check.ms, status: check.error ?? result?.status,
                        field: result?.fields?.includes("kararNo") });
                }
            }
            if (matches(data.text, terms)) {
                row.rank = rank;
                break;
            }
        }
    });
    return row;
}

const previous = existsSync(file) ? readFileSync(file, "utf8").trim().split(/\r?\n/).filter(Boolean).map(JSON.parse) : [];
if (previous.some(row => Date.parse(row.retryAt) > Date.now())) throw Error("Kaynak bekleme süresinde");
for (const test of probes("courts")) {
    if (previous.some(row => row.id === test.id)) continue;
    const row = await measure(test);
    const { checks = [], ...summary } = row;
    appendFileSync(file, [...checks, summary].map(value => JSON.stringify(value)).join("\n") + "\n");
    console.log(row.id, row.status, row.count, row.rank, row.reads.length);
    if (stopped(row)) break;
    await pause();
}
