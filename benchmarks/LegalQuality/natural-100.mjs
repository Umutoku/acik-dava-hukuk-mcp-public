import assert from "node:assert/strict";
import { appendFileSync, existsSync, readFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { digest, original, reserved, preview } from "./frozen.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state, output, approved] = process.argv;
const lines = readFileSync(new URL("natural-100.txt", import.meta.url),"utf8").trim().split(/\r?\n/);
assert.equal(digest(lines),"bd7033171a66f86344b22dadbb0e2adc00cf3a94aff4c486548d2168bac6ed90");
const questions = lines.map((line,i) => {
    const [number, article, question] = line.split("|");
    return {id:"N"+String(i+1).padStart(3,"0"),question,target:number+" madde "+article};
});
assert.equal(new Set(questions.map(q=>q.target)).size,100);
assert.equal(new Set([...original.all,...questions].map(q=>q.question).concat(reserved.map(q=>q[1]))).size,236);
assert.ok(questions.every(q=>!original.single.some(p=>p.search.query===q.target) && !reserved.some(r=>r[3]===q.target)));
const plans = await session(exe,state,[],async call=>{
    const rows=[];
    for (const question of questions) {
        const {id, searches, pending} = await preview(call,question);
        const request = searches.find(r=>r.source==="kanun");
        if (request) assert.equal(request.page,1);
        rows.push({id,request,alternatives:searches.filter(s=>s.source!=="kanun").map(s=>s.source), pending});
    }
    return rows;
});
const fingerprint = digest(plans);
if(!output){
    for(const p of plans) console.log(p.id,p.request?.filters.lawNumber??"-",p.request?.query??JSON.stringify(p));
    console.log(fingerprint);
    process.exit(0);
}
assert.equal(fingerprint, approved);
const done = existsSync(output) ? readFileSync(output,"utf8").trim().split(/\r?\n/).filter(Boolean).map(JSON.parse) : [];
for (const [index,row] of done.entries()) {
    assert.equal(row.fingerprint,fingerprint);
    assert.equal(row.id,plans[index].id);
}
for(const [index,plan] of plans.entries()){
    if(index<done.length) continue;
    const {id,request} = plan;
    const row = {...plan,fingerprint,status:"no-law-plan",rank:null};
    if(request){
        // The MCP transport enforces the shared source budget as well.
        if(index) await pause(2100);
        const {data,error,ms}=await session(exe,state,["--approve-search",JSON.stringify(request)],
            call=>call("public_search_batch",{searches:[request],maxPages:1}));
        const run=data.runs?.[0];
        const cards=data.cards??[];
        const addresses=cards.map(({document:d})=>{
            const address=d.details?.article??(cards.length===1 ? run?.article?.address : null);
            return d.source==="kanun" && address ? d.esasNo+" "+address : null;
        });
        const pos=addresses.indexOf(questions[index].target);
        Object.assign(row,{status:error??run?.status??"unknown",count:cards.length,rank:pos>=0?pos+1:null,
            first:addresses[0]??null,matchedBy:cards[pos]?.document.details?.matchField,
            cached:run?.cached,retryAt:run?.retryAt,ms});
    }
    appendFileSync(output,JSON.stringify(row)+"\n");
    console.log(id,row.status,row.rank,row.count);
    if(row.retryAt || /blocked|captcha|limited|denied|unavailable/.test(row.status)) break;
}
