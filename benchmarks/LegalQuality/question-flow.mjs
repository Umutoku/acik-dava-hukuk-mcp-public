import assert from "node:assert/strict";
import { appendFileSync, readFileSync, readdirSync, writeFileSync, existsSync } from "node:fs";
import { join } from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { original, preview, digest } from "./frozen.mjs";
import { assess, needsDecision } from "./probe-ranks.mjs";
import { session } from "./stdio.mjs";

const [, , exe,state,output,approvedFile] = process.argv;
const plans = await session(exe,state,[], async call=>{
    const items=[];
    for (const question of original.all) items.push(await preview(call,question));
    return items;
});
// Pin reviewed public calls. A planner change requires another offline review.
const fingerprint = digest(plans.map(({id,question,searches})=>({id,question,searches})));
console.log("plans",plans.length,fingerprint);
if (!output) process.exit(0);
assert.equal(fingerprint,"308c17bb9a74cd14c720bfe19f44475b79e367d9b767b792a098b1662a536b7a");
const readLines = path=>readFileSync(path,"utf8").split(/\r?\n/).filter(Boolean).map(JSON.parse);
const prior = readLines(approvedFile).filter(r=>r.id);
const journal=join(state,"network-journal");
const files=()=>new Set(readdirSync(journal).filter(f=>/^[a-f0-9]{32}\.json$/.test(f)));
const remaining=plans.slice();
if (existsSync(output)) {
    const done=readLines(output);
    for (const row of done) {
        assert.equal(row.fingerprint,fingerprint);
        const index=remaining.findIndex(p=>p.id===row.id);
        assert.ok(index>=0);
        remaining.splice(index,1);
    }
} else writeFileSync(output,"",{flag:"wx"});
const available=new Map();
function lane(s) {
    if (["yargitay","danistay","bedesten"].includes(s)) return "bedesten";
    if (["kanun","mevzuat-surum"].includes(s)) return "kanun";
    if (["kik-decisions","ekap-tenders"].includes(s)) return "edevlet";
    return s.split("-")[0];
}
const ready=p=>Math.max(0,...p.searches.map(s=>available.get(lane(s.source))??0));
while (remaining.length) {
    const index=remaining.findIndex(p=>ready(p)<=Date.now());
    if (index<0) {
        await delay(Math.max(10,Math.min(...remaining.map(ready))-Date.now()));
        continue;
    }
    const plan=remaining.splice(index,1)[0];
    const {id,searches}=plan;
    const ids=original.all.find(q=>q.id===id).ids;
    const keys=prior.filter(r=>ids.includes(r.id)).flatMap(r=>r.reads.map(v=>v.key));
    assert.ok(keys.every(k=>/^(bedesten|uyap-emsal|danistay-portal):[0-9]{1,20}$/.test(k)));
    const row={id,fingerprint,planMs:plan.ms,searches,pending:plan.pending,
        approval:searches.length?"exact":"local-document",runs:[],checks:[],read:"not-needed"};
    const start=performance.now(),before=files();
    const elapsed=()=>plan.ms+Math.round(performance.now()-start);
    if (searches.length) {
        const args=[...searches.flatMap(s=>["--approve-search",JSON.stringify(s)]),
            ...keys.flatMap(k=>["--approve-read",k])];
        await session(exe,state,args,async call=>{
            const {data,error,ms}=await call("public_search_batch",{searches,maxPages:1});
            row.searchMs=ms;
            row.status=error??data.status;
            row.runs=(data.runs??[]).map(r=>({source:r.source,status:r.status,returned:r.returned,
                page:r.page,more:r.hasMore,cached:r.cached,retryAt:r.retryAt}));
            row.cards=data.cards?.length??0;
            row.assessed=ids.map(k=>assess(k,data));
            if (row.assessed.some(a=>a.rank)) row.firstEvidenceMs=elapsed();
            const verify=async args=>{
                const check=await call("public_citation_verify",args);
                row.checks.push({status:check.error??check.data.checks?.[0]?.status,
                    kind:args.claims[0].kind,ms:check.ms});
            };
            for (const r of data.runs??[]) if (r.citationVerifyArguments) await verify(r.citationVerifyArguments);
            if (!needsDecision(ids)) return;
            const candidate=data.cards?.find(c=>c.document.nextAction?.tool==="public_read")?.document;
            if (!candidate) { row.read="no-card";return; }
            row.key=candidate.id;
            if (!keys.includes(candidate.id)) {row.read="needs-review";return;}
            const action=candidate.nextAction;
            assert.deepEqual(action.arguments,{id:candidate.id,offset:0});
            await delay(4100);
            const read=await call(action.tool,action.arguments);
            row.readMs=read.ms;
            row.read=read.error??read.data.source?.state;
            if (read.error) {
                assert.ok(!read.data.text);
                row.retryAt=read.data.retryAt;
                return;
            }
            for (const k of ["id","court","esasNo","kararNo","decisionDate"])
                assert.equal(read.data.source[k],candidate[k]);
            row.assessed=ids.map(k=>assess(k,data,{id:candidate.id,text:read.data.text}));
            if (!row.firstEvidenceMs && row.assessed.some(a=>a.rank)) row.firstEvidenceMs=elapsed();
            if (read.data.citationVerifyArguments) await verify(read.data.citationVerifyArguments);
            else row.citationIssue=!!read.data.citationIssue;
        });
    } else {
        row.status="local-document";
        row.assessed=ids.map(k=>assess(k,{}));
    }
    row.totalMs=elapsed();
    const added=[...files()].filter(f=>!before.has(f));
    row.http=added.map(f=>{
        const {host,outcome,httpStatus}=JSON.parse(readFileSync(join(journal,f),"utf8"));
        return {host,outcome,httpStatus};
    });
    for (const s of searches) available.set(lane(s.source),Date.now()+4300);
    appendFileSync(output,JSON.stringify(row)+"\n");
    console.log(id,row.status,row.cards,row.read,row.http.length);
}
