import assert from "node:assert/strict";
import { appendFileSync, writeFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";
import { rows } from "./dataset.mjs";
import { preview, digest } from "./frozen.mjs";
import { session } from "./stdio.mjs";
import { matches } from "./score.mjs";

const [, , exe,state,output,approval] = process.argv;
const cases=rows("publisher-questions");
const plans=await session(exe,state,[],async call=>{
    const results=[];
    for(const [id,source,expected,terms,question] of cases) {
        const {searches}=await preview(call,{id,question});
        const request=searches.find(s=>s.source===source);
        const correct=request?.query===expected || (id.startsWith("C") && request?.query==='"'+expected+'"');
        results.push({id,source,request,correct});
    }
    return results;
});
const hash=digest([cases,plans]);
if(!output){
    for(const p of plans) console.log(p.id,p.source,p.correct,p.request?.query);
    console.log(hash);
    process.exit(0);
}
assert.equal(hash,approval);
writeFileSync(output,"",{flag:"wx"});
const lanes=Map.groupBy(plans,p=>({
    yargitay:"bedesten",danistay:"bedesten","ekap-tenders":"edevlet","kik-decisions":"edevlet"
}[p.source]??p.source));
const queues=[...lanes.values()];
async function worker(){
    while(queues.length){
        const group=queues.shift();
        for (const p of group){
            const {id,request}=p;
            const terms=cases.find(q=>q[0]===id)[3];
            const result={...p,hash,status:"no-plan",rank:null};
            if(request){
                if(p!==group[0]) await delay(4300);
                const {data,error,ms}=await session(exe,state,["--approve-search",JSON.stringify(request)],
                    call=>call("public_search_batch",{searches:[request],maxPages:1}));
                const run=data.runs?.[0];
                const docs=(data.cards??[]).map(c=>c.document);
                const index=docs.findIndex(d=>{
                    if(d.source!==p.source) return false;
                    if(id.startsWith("C")) return matches([d.title,d.text,d.details?.excerpt].join(" "),terms);
                    if(p.source==="ekap-tenders") return d.esasNo===terms;
                    if(p.source==="gib") return d.details?.documentNumber===terms;
                    if(p.source==="advertising-board") return d.details?.issueNumber===terms;
                    return d.kararNo===terms;
                });
                const key=docs[0]?.id;
                Object.assign(result,{status:error??run?.status??"unknown",ms,count:docs.length,rank:index<0?null:index+1,
                    key:id.startsWith("C") && /^(?:bedesten:\d{1,20}|aym-(?:norm|individual):[a-f0-9-]{36}|sayistay-daire:\d+|uyusmazlik:\d+\/\d+:\d+\/\d+)$/i.test(key)?key:undefined,
                    readable:docs[0]?.nextAction?.tool==="public_read",retryAt:run?.retryAt});
            }
            console.log(id,result.status,result.rank,result.count,result.key??"");
            appendFileSync(output,JSON.stringify(result)+"\n");
        }
    }
}
await Promise.all([worker(),worker()]);
