import assert from "node:assert/strict";
import { readFileSync, writeFileSync, appendFileSync } from "node:fs";
import { setTimeout as pause } from "node:timers/promises";
import { session } from "./stdio.mjs";
import { digest } from "./frozen.mjs";
import { rows } from "./dataset.mjs";
import { matches } from "./score.mjs";

const [, , exe,state,input,output,approved] = process.argv;
const cases=rows("publisher-questions");
const raw=readFileSync(input,"utf8").trim();
const items=raw.startsWith("[") ? JSON.parse(raw).filter(r=>r.request.query.startsWith('"')&&r.keys.length)
    .map(({id,request,keys})=>({id,request,key:keys[0]})) : raw.split(/\r?\n/).map(JSON.parse)
    .filter(r=>r.id.startsWith("C") && r.readable && r.key && !r.retryAt).sort((a,b)=>a.id.localeCompare(b.id));
for (const item of items) {
    const [,source,query]=cases.find(q=>q[0]===item.id);
    const phrase=item.request.query.startsWith('"')?'"'+query+'"':query;
    assert.deepEqual(item.request,{source,query:phrase,page:1,filters:{}});
    assert.match(item.key,/^(bedesten:\d{1,20}|aym-(individual|norm):[a-f0-9-]{36})$/i);
}
const hash=digest(items);
if (!output) {
    console.log(items.map(r=>[r.id,r.key]),hash);
    process.exit(0);
}
assert.equal(approved,hash);
writeFileSync(output,"",{flag:"wx"});
for (const {id,key,request} of items) {
    if (id!==items[0].id) await pause(4300);
    const result=await session(exe,state,["--approve-search",JSON.stringify(request),"--approve-read",key],async call=>{
        const search=await call("public_search_batch",{searches:[request],maxPages:1});
        const doc=search.data.cards?.[0]?.document;
        if(doc?.id!==key) return {id,status:search.error??search.data.runs?.[0]?.status??"changed",read:false};
        assert.deepEqual(doc.nextAction.arguments,{id:key,offset:0});
        await pause(4300);
        const read=await call("public_read",doc.nextAction.arguments);
        if(read.error) return {id,status:read.error,read:false};
        for(const field of ["id","court","esasNo","kararNo","decisionDate"]) assert.equal(read.data.source[field],doc[field]);
        let text=read.data.text;
        let next=read.data.nextReadArguments;
        while(next){
            assert.deepEqual(next,{id:key,offset:text.length});
            const chunk=await call("public_read",next);
            assert.equal(chunk.error,null);
            assert.equal(chunk.data.source.id,key);
            assert.ok(chunk.data.text.length);
            text+=chunk.data.text;
            next=chunk.data.nextReadArguments;
        }
        assert.equal(text.length,read.data.totalCharacters);
        const claim=read.data.citationVerifyArguments;
        const check=claim?await call("public_citation_verify",claim):null;
        return {id,status:read.data.source.state,read:true,
            topic:matches(text,cases.find(q=>q[0]===id)[3]),length:text.length,
            citation:check?.error??check?.data.checks?.[0]?.status??"no-handoff"};
    });
    appendFileSync(output,JSON.stringify(result)+"\n");
    console.log(result);
}
