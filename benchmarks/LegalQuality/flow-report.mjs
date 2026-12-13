import assert from "node:assert/strict";
import { isDeepStrictEqual } from "node:util";
import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { original } from "./frozen.mjs";
import { probes } from "./dataset.mjs";
import { timing } from "./metrics.mjs";
import { confusion, rankSummary, directAssessment, topicAddresses, planDelta } from "./relevance.mjs";

const [, , work,out] = process.argv;
const read=p=>readFileSync(p,"utf8");
const json=name=>JSON.parse(read(join(out,name+".json")));
const prior=json("hukuk-mcp-ak-ikinci-tur");
const baseline=json("hukuk-mcp-kalite-100");
const {builds,review}=json("hukuk-mcp-insan-incelemesi");
const flow=read(join(work,"question-flow.jsonl")).trim().split(/\r?\n/).map(JSON.parse);
const keyed=new Map(flow.map(r=>[r.id,r]));
assert.equal(flow.length,100);
assert.equal(keyed.size,100);
const expected=new Map(original.single.map(t=>[t.id,t.search]));
const direct=prior.articles.map(r=>directAssessment(expected.get(r.id).query,r));
const keywords=prior.live.filter(r=>r.draft.source==="kanun").map(r=>topicAddresses(expected.get(r.id).query,r));
const ids=probes("articles").map(t=>t.id);
const changes=original.all.map(q=>{
    const [a,b]=builds.map(v=>v.rows.find(r=>r.id===q.id));
    const run=keyed.get(q.id);
    assert.deepEqual(b.searches,run.searches);
    assert.deepEqual(run.assessed.map(t=>t.id),q.ids);
    return planDelta(q,q.ids.map(i=>expected.get(i).source),a,b);
});
const count=items=>Object.fromEntries(Object.entries(Object.groupBy(items,x=>x)).map(([k,v])=>[k,v.length]));
const online=flow.filter(r=>r.searches.length);
const stats={
    direct:rankSummary(direct),keyword:rankSummary(keywords),
    naturalLaw:rankSummary(ids.map(id=>keyed.get(id).assessed[0])),
    detector:confusion(direct),delta:count(changes.map(t=>t.status)),
    reserved:["previous","candidate"].map(k=>count(review.map(t=>t[k].grade))),
    status:count(flow.map(r=>r.status)),read:count(flow.map(r=>r.read)),
    citations:count(flow.flatMap(r=>r.checks.map(c=>c.status))),
    pending:flow.filter(r=>r.pending.length).map(r=>r.id),
    http:flow.flatMap(r=>r.http).length,hosts:count(flow.flatMap(r=>r.http.map(a=>a.host))),
    pages:flow.flatMap(r=>r.runs).length,cacheHits:flow.flatMap(r=>r.runs).filter(r=>r.cached).length,
    first:online.filter(t=>t.firstEvidenceMs!=null).length,
    completed:online.filter(t=>t.cards>0).length,
    compound:flow.filter(t=>t.id.startsWith("X") && t.runs.length>0).length,
    whole:flow.filter(t=>t.id.startsWith("X") && !t.pending.length && t.runs.every(s=>s.returned>0)).length
};
const times=builds.map(b=>timing(b.rows.filter(t=>!t.id.startsWith("H")).map(t=>t.ms)));
const table=["# Arama kalitesi · Uçtan uca ölçüm","",
"12 Aralık 2026 · Yalnız yerel aday · 100 sabit soru ve 36 ayrı planlama sorusu","",
"## Sonuçların kapsamı","",
"Her soru için ilk girdi yalnız Türkçe soruydu. Hazır sorguların özeti önceden incelenen kamu planıyla eşleşince aynı parametrelerle ilk sayfa arandı. Her soru ayrı bir MCP oturumu kullandı. İlk okunabilir karar için daha önce o soruda görülen kimlikler dışında onay verilmedi. Sorgu metni, resmî karar içeriği ve kişisel belgeler bu rapora kaydedilmedi.","",
"Toplam "+online.length+" toplu çağrıdan "+stats.completed+" tanesi en az bir kayıt döndürdü. "+stats.compound+" birleşik soru ayrı ayrı çalıştırıldı. "+stats.whole+" soruda tüm plan dalları hazırdı ve her çağrı kayıt döndürdü. Bu ölçüm beklenen her hukuki yanıtın bulunduğunu göstermez. Eksik girdili planlar "+stats.pending.join(", ")+".","",
"## Alaka ve ölçülemeyen sonuçlar","",
"| Küme | İlk sıra | İlk üç | Daha sonra | Adres bulunamadı | Ölçülemedi |",
"|---|---:|---:|---:|---:|---:|"];
for (const [label,s] of [["Doğrudan 42 madde, önceki tur",stats.direct],["8 içerik araması, önceki tur",stats.keyword],["Aynı 42 soru doğal dille, bu tur",stats.naturalLaw]]) {
    table.push("| "+[label,s.first,s.top3,s.later,s.miss,s.unknown].join(" | ")+" |");
}
table.push("","Doğru kanun ve madde adresi referans alındı. Metinde anahtar kelime arayan eski denetimde "+stats.detector.tp+" doğru olumlu, "+stats.detector.fn+" yanlış olumsuz, "+stats.detector.fp+" yanlış olumlu, "+stats.detector.tn+" doğru olumsuz, "+stats.detector.unknown+" ölçülemeyen sonuç vardı. Doğrudan örnekte yanlış adres bulunmadığından yanlış olumlu oranı hesaplanamaz. M07 için bozma yerine bozar kullanılıyor. V03 için Pişmanlık ve ıslah başlığı gövdenin hemen önünde. Sözcük sinyali hukuki doğruluk puanı değildir. Kararların bağımsız insan etiketleri henüz yok.","",
"## Süre ve maliyet","",
"| Aşama | Adet | Medyan / p95 / en yüksek (ms) |","|---|---:|---:|",
"| v0.2.0 ağsız plan | 100 | "+times[0]+" |",
"| Aday ağsız plan | 100 | "+times[1]+" |",
"| Toplu arama | "+online.length+" | "+timing(online.map(t=>t.searchMs))+" |",
"| İlk gözlenen adres veya konu sinyali | "+stats.first+" | "+timing(online.filter(t=>t.firstEvidenceMs!=null).map(t=>t.firstEvidenceMs))+" |",
"| Plan, oturum, arama ve varsa okuma ile atıf | "+online.length+" | "+timing(online.map(t=>t.totalMs))+" |","",
"İki sürüm aynı bilgisayarda aynı sırada çevrimdışı planlandı. Canlı süre yalnız adayda ölçüldü. Süreler ilk sayfayla sınırlıdır. Soru içi bekleme dahil, sorular arası test sırası ve insan bekleme süresi hariçtir. İlk sinyal birleşik sorularda herhangi bir dalda görülen ilk işarettir. Sinyal bulunmayanlar süre dağılımına katılmadı. Yerel PDF ek kontrolü ve takip turları bu ilk ölçüme eklenmedi.","",
"İlk turda yerel ağ günlüğünde "+stats.http+" HTTP girişimi, "+stats.pages+" kaynak sayfası yanıtı ve "+stats.cacheHits+" sayfa önbelleği isabeti görüldü. Başarısız kaynaklar da sayfa yanıtı sayılır. Oturumlar ayrı olduğu için bu ölçüm sıcak önbellek hızını göstermez. Hazır sorgu ve sayfa onayları değiştirilemez. Yeni anahtarlar için needs-review geçerlidir.","",
"## Soru bazında karşılaştırma","",
"Plan kapsamı 0 ise hedef kaynaklardan en az biri eksik, 1 ise kaynaklar var ama argümanlar eksik, 2 ise tüm hedef kaynaklara argüman üretildi. Bu puan sorgu içeriğini ölçmez. Okuma ve atıf alanı ilk turu gösterir. Her sorunun ayrı kaynak sonuçları ve bekleme zamanları JSON dosyasındadır.","",
"| Kod | Eski → yeni plan | Durum | Kart | Okuma | Atıf | HTTP | Sayfa | Önbellek | İlk işaret ms | Toplam ms |",
"|---|---|---|---:|---|---|---:|---:|---:|---:|---:|");
for(const c of changes){
    const r=keyed.get(c.id);
    const state=r.runs.map(s=>s.source+" "+s.status).join(", ") || r.status;
    table.push("| "+[c.id,c.prior+" → "+c.candidate,state,r.cards??0,r.read,r.checks.map(t=>t.status).join(", ")||"—",r.http.length,r.runs.length,
        r.runs.filter(s=>s.cached).length,r.firstEvidenceMs??"—",r.totalMs].join(" | ")+" |");
}
const livePairs=baseline.paired.map(({id,target,status,count})=>{
    const current=keyed.get(id);
    const request=current.searches.find(r=>r.source===target.source);
    const run=current.runs.find(r=>r.source===target.source);
    return {id,previous:status,oldCount:count,sameRequest:isDeepStrictEqual(target,request),
        current:run?.status??"missing",newCount:run?.returned??null};
});
table.push("","## Sürüm karşılaştırması ve canlı kaynak değişimi","",
    "Sabit 100 soruda plan kapsamı iyileşen "+(stats.delta.better??0)+", aynı kalan "+(stats.delta.same??0)+
    ", gerileyen "+(stats.delta.worse??0)+", ölçülemeyen "+(stats.delta.unknown??0)+". Üstteki her satır iki sürümde aynı soru için ölçülen planı gösterir.",
    "","Önceki 20 canlı örnekte kaynak önceden seçilmişti. Bu turda planlayıcının seçtiği aynı kaynak dalı varsa onun ilk sayfası listelenir. İstek ve zaman değişimi, kurum yanıtı ve yazılım değişikliği iç içe olabilir. Kayıt artışı doğrudan yazılıma atfedilmedi.",
    "","| Kod | İstek aynı mı | Önceki canlı durum / kayıt | Aday canlı durum / kayıt |","|---|---|---|---|");
for(const p of livePairs) table.push("| "+[p.id,p.sameRequest?"Evet":"Hayır",p.previous+" / "+p.oldCount,p.current+" / "+(p.newCount??"—")].join(" | ")+" |");
const prefix=join(out,"hukuk-mcp-ak-dorduncu-tur");
const results=flow.map(({searches,...r})=>r);
writeFileSync(prefix+".md",table.join("\n")+"\n",{flag:"wx"});
writeFileSync(prefix+".json",JSON.stringify({stats,changes,livePairs,direct,keywords,results},null,2),{flag:"wx"});
console.log({...stats,hosts:Object.keys(stats.hosts).length});
