import {session} from "./stdio.mjs";
import {rows} from "./dataset.mjs";
import {setTimeout as pause} from "node:timers/promises";
import {writeFileSync} from "node:fs";
const [,,exe,state,file]=process.argv;
const cases=rows("publisher-questions").slice(0,3);
const result=[];
for(const [id,source,phrase] of cases){
    for(const query of [phrase,'"'+phrase+'"']){
        if(result.length) await pause(3000);
        const request={source,query,page:1,filters:{}};
        const {data,error}=await session(exe,state,["--approve-search",JSON.stringify(request)],call=>
            call("public_search_batch",{searches:[request],maxPages:1}));
        const run=data.runs?.[0];
        const keys=(data.cards??[]).map(c=>c.document.id);
        result.push({id,request,keys,status:error??run?.status});
        console.log(id,query,run?.status,keys);
        if(run?.retryAt) break;
    }
}
writeFileSync(file,JSON.stringify(result),{flag:"wx"});
