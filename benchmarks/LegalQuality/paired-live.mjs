import assert from "node:assert/strict";
import { writeFileSync, appendFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { session } from "./stdio.mjs";
import { dataset } from "./dataset.mjs";

const [, , exe, state, output] = process.argv;
// A plan change requires a new review. Never pass through arbitrary text as a live approval.
const content = {searchIn:"content"};
const cases = [
    ["M01","kira bedeli",{...content,lawNumber:"6098"}], ["M09","hakaret",{...content,lawNumber:"5237"}],
    ["I03","pazarlık usulü",{...content,lawNumber:"4734"}], ["I05","aşırı düşük teklif",{...content,lawNumber:"4734"}],
    ["I08","idareye şikayet",{...content,lawNumber:"4734"}], ["S03","arabulucu",{...content,lawNumber:"4857"}],
    ["S09","çalışma süresi",{...content,lawNumber:"4857"}], ["T07","ticari reklam",{...content,lawNumber:"6502"}],
    ["M12","2/2239"], ["M13","143",{period:28}],
    ["M14","öğretmenlik mesleği",{from:"2024-06-01",to:"2024-07-31"}],
    ["K15","mülkiyet"], ["K16","mülkiyet"],
    ["V10","39148",{lawNumber:"6802"}],
    ["V11","sirkuler",{from:"2026-05-21",to:"2026-05-21",lawNumber:"3568"}],
    ["V12","VUK-194/2025-15"], ["S13","2022/14"], ["S14","yonetmelik:sosyal sigorta"],
    ["T11","2022/1358"], ["T12","24-27/653-272"]
];
const allowed = new Set(["kanun","tbmm-teklif","tbmm-komisyon","tbmm-tutanak","gib","sgk",
    "aym-norm","aym-individual","kvkk-decisions","competition-decisions"]);
const tests = dataset().single;
const approved = await session(exe,state,[], async call => {
    const result = [];
    for (const [id,query,filters={}] of cases) {
        const {question, search:{source}} = tests.find(t=>t.id===id);
        assert.ok(allowed.has(source));
        const {data} = await call("public_source_list",{query:question});
        const draft = data.arguments?.searches.find(s=>s.source===source);
        assert.deepEqual(draft,{source,query,page:1,filters},id);
        result.push({id,draft});
    }
    return result;
});
if (!output) {
    console.log("Preview only", approved.length);
    process.exit(0);
}
writeFileSync(output,"",{flag:"wx"});
const lanes = Object.values(Object.groupBy(approved,item=>item.draft.source.split("-")[0]));
async function worker() {
    while (lanes.length) {
        const lane = lanes.shift();
        const approvals = lane.flatMap(t=>["--approve-search",JSON.stringify(t.draft)]);
        await session(exe,state,approvals, async call => {
            for (const {id,draft} of lane) {
                const {data,ms,error} = await call("public_search",draft);
                const row = {id, draft, status:error??data.status, ms, count:data.sources?.length??0,
                    article:data.article?.address, retryAt:data.retryAt,
                    locations:data.sources?.map(s=>s.details?.article).filter(Boolean),
                    lawNumbers:draft.source==="kanun" ? data.sources?.map(s=>s.esasNo) : undefined};
                appendFileSync(output, JSON.stringify(row)+"\n");
                console.log(id,row.status,row.count);
                if (row.retryAt || /limit|blocked|denied|captcha/i.test(row.status)) break;
                if (lane.at(-1).id!==id) await delay(4200);
            }
        });
    }
}
await Promise.all([worker(),worker(),worker()]);
