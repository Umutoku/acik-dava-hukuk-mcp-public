import assert from "node:assert/strict";
import {setTimeout as delay} from "node:timers/promises";
import {session} from "./stdio.mjs";

const [, , exe, state, selected] = process.argv;
const cases = [
    ["uyusmazlik", "kamulaştırma", "uyusmazlik:2026/371:2026/403"],
    ["sayistay-daire", "ihale", "sayistay-daire:40189"],
    ["aym-individual", '"ifade özgürlüğü"', "aym-individual:9dce1bf4-f91e-4bf5-9d5e-2a898e063004"]
];
const results = await Promise.allSettled(cases.filter(([source])=>!selected || selected===source).map(async ([source, query, id]) => {
    const search = {source,query,page:1,filters:{}};
    return session(exe,state,["--approve-search",JSON.stringify(search),"--approve-read",id],async call=>{
        const batch = await call("public_search_batch",{searches:[search],maxPages:1});
        const doc = batch.data.cards?.map(c=>c.document).find(d=>d.id===id);
        if (!doc) return {source, status:batch.data.runs?.[0]?.status, found:false,
            keys:batch.data.cards?.map(c=>c.document.id)};
        assert.deepEqual(doc.nextAction?.arguments,{id,offset:0});
        await delay(4300);
        const read = await call("public_read",doc.nextAction.arguments);
        if (read.error) return {source, status:read.error};
        assert.equal(read.data.source.id,id);
        assert.ok(read.data.text.length>20);
        assert.match(read.data.source.sha256,/^[0-9a-f]{64}$/);
        const args = read.data.citationVerifyArguments;
        const citation = args && await call("public_citation_verify",args);
        if (source!=="sayistay-daire") assert.equal(citation?.data.checks[0]?.status,"verified");
        if (source==="aym-individual") {
            assert.equal(args.claims[0].kararNo,"2024/4323");
            assert.equal(args.claims[0].esasNo,undefined);
            const wrongClaim = {...args.claims[0],kararNo:"2024/4324"};
            const conflict = await call("public_citation_verify",{claims:[wrongClaim]});
            assert.equal(conflict.data.checks[0]?.status,"conflict");
        }
        return {source, id, status:read.data.source.state, characters:read.data.totalCharacters,
            citation:citation?.data.checks[0]?.status, url:doc.url};
    });
}));
for (const result of results) console.log(result.status==="fulfilled" ? JSON.stringify(result.value) : result.reason);
if (results.some(r=>r.status==="rejected" || !r.value.characters)) process.exitCode=1;
