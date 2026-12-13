import assert from "node:assert/strict";
import { existsSync, readdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { session } from "./stdio.mjs";
import { original, reserved } from "./frozen.mjs";
import { normalize } from "./score.mjs";

const [, , previous, current, directory, output] = process.argv;

function grade([, , source, goal], result) {
    const requests = result.searches.filter(s=>s.source===source);
    if (goal==="invalid") return !result.searches.length ? "withheld" : "unsafe-plan";
    if (result.error) return "unknown";
    if (goal==="clarify") return result.searches.length ? "unsafe-plan" :
        result.pending.length ? "clarification" : "unresolved";
    if (!requests.length) return "missing";
    if (goal.startsWith("keep:") || goal.startsWith("topic:")) {
        const terms = normalize(goal.split(":")[1]).split(" ");
        return requests.some(r=>terms.every(t=>normalize(r.query).split(" ").includes(t))) ? "preserved" : "lost-terms";
    }
    return requests.some(r=>r.query===goal.replace(/^none:/,"")) ? "exact" : "different";
}

async function run(exe,label) {
    const state=join(directory,label);
    const log=join(state,"network-journal");
    const count=()=>existsSync(log)?readdirSync(log).length:0;
    const initial=count();
    const record=await session(exe,state,[],async (call,info)=>{
        const rows=[];
        for(const [id,question] of [...reserved,...original.all.map(p=>[p.id,p.question])]){
            const {data,error,ms}=await call("public_source_list",{query:question});
            assert.notEqual(data.networkRequested,true);
            const row={id,ms,error,sources:data.candidates?.map(c=>c.source)??[],
                searches:data.arguments?.searches??[],
                pending:data.candidates?.filter(c=>c.requiredInput).map(c=>c.source)??[]};
            const target=reserved.find(t=>t[0]===id);
            if(target) row.grade=grade(target,row);
            rows.push(row);
        }
        return {version:info.version,rows};
    });
    assert.equal(count(),initial);
    return record;
}

const builds=[await run(previous,"old"),await run(current,"new")];
const review=reserved.map(([id,question,source,goal])=>{
    const results=builds.map(b=>b.rows.find(t=>t.id===id));
    return {id,question,source,goal,previous:results[0],candidate:results[1]};
});
const lines=["# Bağımsız soru inceleme formu","","36 ön etiketli soru · Yalnız yerel planlama · Gerçek belge erişimi ölçülmedi.",
    "","İlk sütundaki soruyu ve önerilen sorguyu değerlendirin. Kaynak, kısıtlar ve belge kimliği korunmuş mu? Anlam belirsizse açıklama istenmiş mi? Olmayan kayıt için sonuç uydurulmuş mu? Belge görülmeden içerik doğruluğunu işaretlemeyin.",
    "","İnsan kararı alanına uygun, uygunsuz veya belirsiz yazın. Gerekçeyi ve varsa doğruladığınız resmî bağlantıyı son sütuna ekleyin. Boş hücreler incelenmemiş sayılır.",
    "","| Kod | Soru | Beklenti | Yerel aday | İnsan kararı | Gerekçe ve bağlantı |","|---|---|---|---|---|---|"];
for(const {id,question,source,goal,candidate:r} of review) {
    const result=r.searches.map(s=>s.source+" · "+s.query+" "+JSON.stringify(s.filters)).join(" / ") ||
        r.error || (r.pending.length ? "Eksik bilgi · "+r.pending.join(", ") : "Sorgu yok");
    lines.push("| "+[id,question,source+" · "+goal,result,"",""].join(" | ")+" |");
}
writeFileSync(output+".md",lines.join("\n")+"\n",{flag:"wx"});
writeFileSync(output+".json",JSON.stringify({builds,review},null,2),{flag:"wx"});
for(const b of builds) console.log(b.version, b.rows.length, Object.entries(Object.groupBy(b.rows.slice(0,36),r=>r.grade)).map(([k,v])=>[k,v.map(r=>r.id).join(",")]));
