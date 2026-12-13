import assert from "node:assert/strict";
import { writeFileSync, appendFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { probes } from "./dataset.mjs";
import { matches } from "./score.mjs";
import { session } from "./stdio.mjs";

// Only public keys observed in the baseline. Never grant an unknown replacement.
const approved = new Set([
    "bedesten:71370900", "bedesten:1240067900", "bedesten:1240084900",
    "bedesten:52393500", "bedesten:70348200",
    "bedesten:1240789400", "bedesten:1240313100", "bedesten:1240313600",
    "uyap-emsal:1238500100", "uyap-emsal:1236564200", "uyap-emsal:1236556600"
]);
const [, , exe, state, file, ...selected] = process.argv;
const allowed = ["K04","K14","S10","S11","S12"];
const selection = selected.length ? selected : allowed;
const cases = probes("courts").filter(p => allowed.includes(p.id) && selection.includes(p.id));
assert.equal(cases.length,selection.length);
const approvals = [
    ...cases.flatMap(p => ["--approve-search", JSON.stringify(p.search)]),
    ...[...approved].flatMap(id => ["--approve-read", id])
];
writeFileSync(file, "", { flag: "wx" });
const record = row => appendFileSync(file, JSON.stringify(row) + "\n");
const key = card => card.document.id;
const seen = new Map();

async function examine(call, card) {
    const id = key(card);
    const action = card.document.nextAction;
    assert.equal(action.tool, "public_read");
    assert.deepEqual(action.arguments, {id, offset: 0});
    await pause(9100);
    const {data, error} = await call(action.tool, action.arguments);
    if (error) {
        assert.ok(!data.text && !data.source && !data.citationVerifyArguments);
        if (error !== "identity-unverified" || data.retryAt) {
            record({id, error, retryAt:data.retryAt});
            throw Error(error);
        }
        return {state:"metadata", error};
    }
    for (const field of ["id","court","esasNo","kararNo","decisionDate"])
        assert.equal(data.source[field], card.document[field], field);
    assert.match(data.source.sha256, /^[a-f0-9]{64}$/);
    assert.ok(data.text);
    const row = {state:data.source.state, more:!!data.nextReadArguments,
        issue:data.citationIssue, text:data.text};
    if (id === "bedesten:71370900" && data.source.decisionDate === "21.09.6006") {
        assert.ok(!data.citationVerifyArguments && row.issue);
    }
    if (!data.citationVerifyArguments) {
        assert.ok(row.issue);
        return row;
    }
    const [claim] = data.citationVerifyArguments.claims;
    const check = await call("public_citation_verify", {claims:[
        claim, {...claim, key:"wrong", kararNo:claim.kararNo === "2999/999999" ? "2999/888888" : "2999/999999"}
    ]});
    assert.equal(check.error,null);
    const [valid,wrong] = check.data.checks;
    row.check = [valid.status,wrong.status];
    assert.deepEqual(row.check,["verified","conflict"]);
    assert.ok(wrong.fields.includes("kararNo"));
    return row;
}

await session(exe,state,approvals,async call => {
    for (const {id,search,terms} of cases) {
        const batch = () => call("public_search_batch",{searches:[search],maxPages:1});
        await pause(9100);
        const first = await batch();
        const run = first.data.runs?.[0];
        if (first.error || !first.data.cards?.length || run?.retryAt) {
            record({id,error:first.error ?? run?.status,retryAt:run?.retryAt});
            throw Error(first.error ?? run?.status);
        }
        const pool = [...first.data.cards].sort((a,b)=>a.evidence[0].publisherRank-b.evidence[0].publisherRank);
        for (const card of pool.slice(0,3)) {
            if (!approved.has(key(card)) || seen.has(key(card))) continue;
            const observed = await examine(call,card);
            seen.set(key(card), observed);
            console.log(key(card), observed.error ?? observed.state);
        }
        const again = await batch();
        assert.equal(again.data.runs[0].cached,true);
        const cards = again.data.cards;
        assert.deepEqual(cards.map(key).sort(),pool.map(key).sort());
        const results = pool.map((card,i)=>{
            const observed = seen.get(key(card));
            const {text,...evidence} = observed ?? {};
            const rank = cards.findIndex(c=>key(c)===key(card));
            const relevance = cards[rank].relevance;
            assert.equal(card.evidence[0].publisherRank,i+1);
            assert.ok(!cards[rank].document.text && !cards[rank].evidence[0].readPassage);
            return {key:key(card),publisher:i+1,rank:rank+1,signals:relevance.signals,
                match:text ? matches(text,terms) : null,...evidence};
        });
        record({id,cached:true,results});
        console.log(id, results.slice(0,3).map(r=>[r.rank,r.error ?? r.state,r.match,r.signals]));
    }
});
