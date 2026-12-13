import assert from "node:assert/strict";
import { readFileSync, appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { original, digest } from "./frozen.mjs";
import { session } from "./stdio.mjs";
import { assess, needsDecision } from "./probe-ranks.mjs";

const [, , exe, state, first, scopeFile, output] = process.argv;
const scope = JSON.parse(readFileSync(scopeFile,"utf8"));
const records=readFileSync(first,"utf8").trim().split(/\r?\n/).map(JSON.parse);
const reviewed=original.all.map(({id,question})=>({id,question,searches:records.find(r=>r.id===id)?.searches}));
assert.equal(digest(reviewed),"308c17bb9a74cd14c720bfe19f44475b79e367d9b767b792a098b1662a536b7a");
assert.equal(new Set(scope.map(q=>q.id)).size,scope.length);
writeFileSync(output,"",{flag:"wx"});

for (const {id,key} of scope) {
    const row=records.find(t=>t.id===id);
    const ids=original.all.find(t=>t.id===id).ids;
    if (key) {
        assert.ok(needsDecision(ids) && row.read==="needs-review");
        assert.equal(key,row.key);
        assert.match(key,/^(bedesten|uyap-emsal|danistay-portal):\d{1,20}$/);
    } else {
        assert.equal(row.runs.length,1);
        assert.ok(["timeout","unavailable"].includes(row.runs[0].status) && !row.runs[0].retryAt);
    }
    const args=row.searches.flatMap(s=>["--approve-search",JSON.stringify(s)]);
    if(key) args.push("--approve-read",key);
    const outcome=await session(exe,state,args,async call=>{
        const result=await call("public_search_batch",{searches:row.searches,maxPages:1});
        const data=result.data;
        const item={id,key,status:result.error??data.status,count:data.cards?.length??0,
            runs:data.runs?.map(r=>[r.source,r.status,r.retryAt])};
        if (!key) return {...item,assessment:assess(id,data)};
        const first=data.cards?.find(c=>c.document.nextAction?.tool==="public_read")?.document;
        if(first?.id!==key) return {...item,read:"changed"};
        assert.deepEqual(first.nextAction.arguments,{id:key,offset:0});
        await pause(5000);
        const read=await call("public_read",first.nextAction.arguments);
        if(read.error) return {...item,read:read.error,retryAt:read.data.retryAt};
        for(const attr of ["id","court","esasNo","kararNo","decisionDate"])
            assert.equal(read.data.source[attr],first[attr]);
        item.read=read.data.source.state;
        item.assessment=ids.filter(k=>needsDecision([k])).map(k=>assess(k,data,{id:key,text:read.data.text}));
        const claim=read.data.citationVerifyArguments;
        if(claim) {
            const check=await call("public_citation_verify",claim);
            item.citation=check.error??check.data.checks[0]?.status;
        } else item.citation="no-handoff";
        return item;
    });
    appendFileSync(output,JSON.stringify(outcome)+"\n");
    console.log(id,outcome.status,outcome.read,outcome.citation);
    if (outcome.retryAt) break;
    await pause(5000);
}
