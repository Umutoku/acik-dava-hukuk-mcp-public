import assert from "node:assert/strict";
import {readFileSync,writeFileSync} from "node:fs";
import {digest} from "./frozen.mjs";

const [, , beforeFile, afterFile, output, pagesFile] = process.argv;
const pages = pagesFile ? JSON.parse(readFileSync(pagesFile,"utf8")) : null;
if (pages) assert.equal(pages.length,100);
const lines = readFileSync(new URL("natural-100.txt",import.meta.url),"utf8").trim().split(/\r?\n/);
assert.equal(digest(lines),"bd7033171a66f86344b22dadbb0e2adc00cf3a94aff4c486548d2168bac6ed90");
function load(file) {
    const data = readFileSync(file,"utf8").trim().split(/\r?\n/).map(JSON.parse);
    assert.equal(data.length,lines.length);
    assert.equal(digest(data.map(({id,request,alternatives,pending})=>({id,request,alternatives,pending}))),data[0].fingerprint);
    for (const [i,row] of data.entries()){
        assert.equal(row.id,"N"+String(i+1).padStart(3,"0"));
        assert.equal(row.fingerprint,data[0].fingerprint);
    }
    return data;
}
const before=load(beforeFile),after=load(afterFile);
function cause(row) {
    if (row.rank) return "Bulundu";
    if (!row.request) return row.pending.length ? "İhale ilanı yönlendirmesi" : "Kanun planı yok";
    if (!["ok","no-results"].includes(row.status)) return row.status;
    if (/^\d+$/.test(row.request.query)) return "Yalnız kanun numarası";
    if (row.request.filters.lawNumber) return "İfade hedefi kaçırdı";
    return row.request.filters.searchIn==="content" ? "Katalogda içerik" : "Soru başlık olarak arandı";
}
function metrics(rows){
    return {questions:rows.length,searches:rows.filter(r=>r.request).length,
        ok:rows.filter(r=>r.status==="ok").length,cached:rows.filter(r=>r.cached).length,
        first:rows.filter(r=>r.rank===1).length,top3:rows.filter(r=>r.rank && r.rank<=3).length,
        found:rows.filter(r=>r.rank).length,missing:rows.filter(r=>!r.rank).map(r=>r.id)};
}
const rows=lines.map((line,i)=>{
    const [number,article,question]=line.split("|");
    const pdf="https://www.mevzuat.gov.tr/MevzuatMetin/1."+ (["213","193"].includes(number)?4:5)+"."+number+".pdf";
    const item=after[i];
    const local = pages?.[i];
    if (local) {
        assert.equal(local.id,item.id);
        assert.equal(local.number,number);
        assert.equal(local.article,article);
        assert.ok(Number.isInteger(local.start) && local.start>0 && local.end>=local.start);
        assert.match(local.sha256,/^[0-9a-f]{64}$/);
    }
    return {id:item.id,question,number,article,pdf,cause:cause(before[i]),before:before[i],after:item,local};
});
const summary={before:metrics(before),after:metrics(after),
    reasons:Object.fromEntries(Object.entries(Object.groupBy(rows,r=>r.cause)).map(([k,v])=>[k,v.length])),
    lost:rows.filter(r=>r.before.rank&&!r.after.rank).map(r=>r.id)};
console.log(JSON.stringify({...summary,before:{...summary.before,missing:summary.before.missing.length}}));
const b=summary.before,a=summary.after;
const table=["# Doğal dille 100 yeni madde araması","","13 Aralık 2026 · Yerel MCP · [İki turun verileri](hukuk-mcp-dogal-dil-100.json)","",
    "| Ölçü | İlk sürüm | Düzeltilen sürüm |","|---|---:|---:|",
    ...[["MCP planlama çağrısı","questions"],["MCP araması","searches"],["Araç durumu ok","ok"],["Önbellekten","cached"],
        ["Doğru adres ilk sırada","first"],["İlk üçte","top3"],["İlk sayfada","found"]].map(([name,key])=>"| "+name+" | "+b[key]+" | "+a[key]+" |"),
    "", "100 soru ve 100 farklı adres, ilk ölçümden önce sabitlendi. Önceki 136 soruyla aynı soru yok. Önceki 42 madde ve 36 ek soruda geçen doğrudan madde adresleri dışarıda tutuldu. Sorularda hedef madde numarası yok. Kapsam, daha önce resmî PDF’leri doğrulanan 13 kanun. İlk ölçüm yeni soru performansıdır. İkinci ölçüm aynı sorular üzerinde geliştirme sonrasını gösterir.",
    "", "Her iki turda public_source_list yalnız soruyu aldı. Kanun planı varsa sorgunun kendisi ve filtreleri değiştirilmeden ayrı stdio oturumunda public_search_batch çalıştı. Onay yalnız ilgili kamu aramasına verildi. Ortak kaynak bütçesi kullanıldı. Plan çıkmayan sorular başarısız sayıldı. Başarı, kanun ve madde numaralarının aynı kartta beklenen adresle eşleşmesidir. Sıralama bir hukuki görüş veya bağımsız insan değerlendirmesi değildir.",
    ...(pages ? ["","Hedef bağlantıları daha önce indirilen resmî PDF’lerdeki sayfaları açar. PDF güncellenirse sayfa numarası kayabilir. Yerel konum kontrolü ile canlı ölçüm ayrı yapıldı. JSON içindeki local alanı, yerel kopyada madde numarasıyla doğrudan okunan metnin SHA-256 özeti ile sayfa aralığını içerir. Bu alan canlı çağrıdan gelmez."] : []),
    "", "## İlk turdaki sonuçlar","",...Object.entries(summary.reasons).map(([cause,n])=>"- "+cause+" · "+n),
    "", "## Kanunlara göre","", "| Resmî PDF | Soru | Önce bulundu | Sonra bulundu | Sonra ilk sırada |","|---|---:|---:|---:|---:|",
    ...Object.values(Object.groupBy(rows,r=>r.number)).map(group=>{
        const {number,pdf}=group[0];
        return "| ["+number+"]("+pdf+") | "+[group.length,group.filter(r=>r.before.rank).length,group.filter(r=>r.after.rank).length,group.filter(r=>r.after.rank===1).length].join(" | ")+" |";
    }),
    "", "## Soru bazında inceleme","", "Önce ve sonra değerleri doğru adresin sırasıdır. Çizgi, hedef bulunamadı demektir. Başlık ve gövde, eşleşmenin PDF’deki yerini belirtir. Konu aramasında en çok 10 aday döner. Ayrıntılı sorgular, kapsam, süre ve durumlar JSON dosyasındadır.",
    "", "| Kod | Soru | Hedef | İlk tur teşhisi | Önce | Sonra | Yeni eşleşme | İlk aday |","|---|---|---|---|---:|---:|---|---|",
    ...rows.map(r=>"| "+[r.id,r.question,"["+r.number+" m. "+r.article+"]("+r.pdf+(r.local?"#page="+r.local.start:"")+")",r.cause,r.before.rank??"—",r.after.rank??"—",
        ({"topic-caption":"Konu, başlık","topic-body":"Konu, gövde",caption:"İfade, başlık",body:"İfade, gövde"})[r.after.matchedBy]??r.after.status,r.after.first??"—"].join(" | ")+" |")];
writeFileSync(output+".md",table.join("\n")+"\n",{flag:"wx"});
writeFileSync(output+".json",JSON.stringify({summary,rows},null,2)+"\n",{flag:"wx"});
