import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { createHash } from "node:crypto";
import { evaluate, timing } from "./metrics.mjs";

const [, , dir, exe, version, date] = process.argv;
const load = key => readFileSync(join(dir, "kalite100-" + key + ".jsonl"), "utf8")
    .trim().split(/\r?\n/).filter(Boolean).map(JSON.parse);
const results = evaluate(load("plan"), ["madde", "karar", "diger"].flatMap(load), load("dogal"));
const { questions, tests, paired, citations } = results;
const meta = { version, date, sha256: createHash("sha256").update(readFileSync(exe)).digest("hex") };
const rows = tests.map(t => t.result).filter(Boolean);
const decisions = rows.filter(r => r.reads);
const read = decisions.flatMap(r => r.reads);
const exact = tests.filter(t => t.search.source === "kanun" && t.result).map(t => t.result);
const count = (list, predicate) => list.filter(predicate).length;
const rate = (list, predicate) => count(list, predicate) + "/" + list.length;
const grouped = (list, key) => Object.entries(Object.groupBy(list, key));
const groups = { K: "İçtihat", M: "Mevzuat ve TBMM", I: "İhale", V: "Vergi", S: "İş ve SGK", T: "Tüketici ve kurumlar", X: "Çok kaynaklı" };
const lines = [];
const line = text => lines.push(text);
function table(headers, data) {
    const row = cells => line("| " + cells.map(v => String(v).replaceAll("|", "\\|")).join(" | ") + " |");
    line("");
    row(headers);
    row(headers.map(() => "---"));
    data.forEach(row);
    line("");
}
line("# Hukuk MCP · 100 Türkçe araştırma sorusu");
line("");
line(date + " · " + version + " · Windows x64 · Yerel stdio");
line("");
line("EXE SHA-256 · " + meta.sha256);
line("");
if (rows.length < tests.length) line("**Ara ölçüm. " + (tests.length - rows.length) + " bağımsız arama eksik.**");
line("## Sonuç");
line("");
line("- " + count(questions, q => q.plan.sources.length) + " soruda kaynak önerildi. " +
    count(questions, q => q.plan.status === "needs-context") + " soruda ek bağlam istendi.");
line("- " + rate(questions, q => q.route.any) + " soruda hedeflerden en az biri önerildi. " +
    rate(questions, q => q.route.all) + " soruda tüm hedefler adaylar arasındaydı. " +
    rate(questions, q => q.actionable) + " soruda tüm hedefler için arama argümanları da üretildi.");
line("- " + rate(rows, r => r.count) + " bağımsız, elle yapılandırılmış aramada en az bir kayıt geldi. " +
    rate(rows, r => r.rank) + " aramada ilk üç içinde tanımlı belge veya konu işareti bulundu.");
line("- " + rate(paired, p => p.count) + " doğal sorguda ve aynı soruların " +
    rate(paired, p => p.curated) + " yapılandırılmış aramasında kayıt döndü. Bunlar kayıt bulma oranlarıdır.");
line("");
line("## Kaynak seçimi ve belgeye erişim");
line("");
line("İlk sütunlar yalnız soruyla çağrılan public_source_list sonucunu ölçer. Son iki sütunda önceden seçilen kaynak ve terimler kullanıldı. Çok kaynaklı bir soruda bütün alt aramalar koşulu sağlamalıdır.");
table(["Alan", "Soru", "İlk aday hedef", "İlk üçte tümü", "Adaylarda tümü", "Arama planında tümü", "Kayıt geldi", "İşaret bulundu"],
    [...Object.entries(groups).map(([k, label]) => [label, questions.filter(q => q.id[0] === k)]), ["Toplam", questions]]
    .map(([label, qs]) => [label, qs.length, count(qs,q=>q.route.top), count(qs,q=>q.route.top3),
        count(qs,q=>q.route.all), count(qs,q=>q.actionable), count(qs,q=>q.records), count(qs,q=>q.hit)]));
line("## Doğal ifade ve yapılandırılmış arama");
line("");
line("Planlayıcının beklenen kaynak için sorgu ürettiği ve metni sorunun içinde aynen geçen seçili örnekler. Aynı sorgu bir kez çalıştırıldı. İlk sırada olmayan hedefi gerektiğinde test seçti. Bu alt küme tüm sorulara genellenemez.");
table(["Kod","MCP’nin ürettiği ifade","Doğal sonuç","Yapılandırılmış ifade","Yapılandırılmış sonuç"],
    paired.sort((a,b)=>a.id.localeCompare(b.id)).map(p => [p.id,p.target.query,p.status + " · " + p.count +
        (p.same ? " (aynı)" : ""),tests.find(t=>t.id===p.id).search.query,p.curatedStatus + " · " + p.curated]));
line("## Kayıt, sıralama ve atıf");
line("");
const addressCount = tests.filter(t => t.result?.address && t.result.law + " " + t.result.address === t.search.query).length;
line("- " + addressCount + "/" + exact.length + " madde aramasında kanun ve adres, " + rate(exact, r=>r.rank) + " aramada ayrıca metin işareti bulundu.");
line("- " + rate(decisions, r=>r.rank===1) + " karar sorgusunda ilk kartta, " +
    rate(decisions, r=>r.rank) + " sorguda ilk üç karttan birinde konu işareti görüldü. " +
    rate(read, r=>r.valid) + " okuma kimlik, esas, karar, özet değeri ve metin denetiminden geçti.");
line("- " + rate(decisions,r=>r.rank || r.reads.filter(x=>x.valid).length===3) +
    " karar sorgusunda ya eşleşme bulundu ya da üç kart kontrol edildi. Kalanlarda tarama eksik.");
const lawChecks = citations.filter(c=>c.negative===undefined);
const positive = citations.filter(c=>c.negative===false);
const negative = citations.filter(c=>c.negative===true);
const distinct = grouped(positive, c=>decisions.find(d=>d.id===c.citation)?.reads.find(r=>r.rank===1)?.key);
line("- İlk karttan atıf kontrolüne giren " + positive.length + " denemede " + distinct.length +
    " farklı karar vardı. " + count(distinct, ([,items])=>items.every(c=>c.status==="verified")) +
    " karar bütün denemelerinde doğrulandı.");
const repeated = distinct.filter(([,items])=>items.length>1);
if (repeated.length) table(["Birden fazla sorguda ilk kart","Sorular","Atıf sonucu"],
    repeated.map(([key,items])=>[key,items.map(c=>c.citation).join(", "),[...new Set(items.map(c=>c.status))].join(", ")]));
line("- public_citation_verify ile " + rate(lawChecks,c=>c.status==="verified") + " madde ve " +
    rate(positive,c=>c.status==="verified") + " karar künyesi doğrulandı. " +
    rate(negative,c=>c.status==="conflict" && c.field) + " kasıtlı yanlış künye karar numarası çelişkisi olarak yakalandı. " +
    count(negative,c=>c.status==="verified") + " yanlış künye doğru kabul edildi.");
table(["Kontrol","Durum","Örnekler"],[["Kanun",lawChecks],["Karar",positive],["Yanlış numara",negative]].flatMap(([label,items]) =>
    grouped(items,c=>c.status).map(([status,group])=>[label,status,group.map(c=>c.citation).join(", ")])));
line("## Süre ve eksik sonuçlar");
line("");
line("Süreler milisaniye cinsinden. Araç çağrısı ile MCP yanıtı arasındaki süre ölçüldü. Süreç açılışı, onay oturumu tekrarı ve istemcinin hız sınırı için beklediği aralıklar dahil edilmedi.");
table(["MCP ölçümü","Adet","Medyan / p95 / en uzun"],[
    ["Kaynak önerisi",questions.map(q=>q.plan)],["Yapılandırılmış ilk çağrı",rows],
    ["Kayıt dönen ilk çağrı",rows.filter(r=>r.count)],["Doğal ifade",paired.filter(p=>!p.same)],
    ["Karar metni",read],["Atıf",citations]
].map(([label,items])=>[label,items.length,timing(items.map(r=>r.ms))]));
table(["Arama veya okumada uyarı","Adet","Kodlar"],
    grouped(rows.filter(r=>r.status!=="ok" || !r.count),r=>r.status).map(([status,g])=>[status,g.length,g.map(r=>r.id).join(", ")]));
line("## Ölçüm sınırları");
line("");
line("- 88 temel arama ve bunları yeniden kullanan 12 birleşik soru var. Birleşik soruların planları bağımsız ölçüldü. Bu 12 soru için temel arama sonuçları yeniden kullanıldı.");
line("- Madde işareti eşleşmese bile doğru belge dönmüş olabilir. Örneğin M07 için beklenen ‘bozma’ ifadesi ‘bozar’ sözcüğüyle eşleşmez.");
line("- Kaynak eşleşmesi tam rota adına dayanır. Genel Bedesten önerisi tek başına Yargıtay rotasına sayılmaz. Ek bağlam istemek bazı sorularda yerinde olabilir.");
line("- Madde ve kurum aramaları public_search ile ilk sayfayı ölçer. Bedesten grubunda public_search_batch ile en çok ilk üç kartın public_read ile gelen ilk 20.000 karakteri incelendi. Eşleşince duruldu.");
line("- Sayı veya künye beklenen sorularda belirlenmiş alanlar kontrol edildi. Konu sorularında sözcük başlangıçları birlikte arandı. Bu test bir kararın hukuki sonucunu, lehe olup olmadığını veya soruyu tam yanıtladığını göstermez. Metin olmayan kartlarda konu doğrulanamadı.");
line("- Atıf testi, okunan ilk kartın verdiği künye ile değiştirilmiş karar numarasını karşılaştırır. Okunamayan veya doğrulama argümanı üretmeyen kartlar atıf örneklemine girmez. Bir dil modelinin yanıtı veya atıf üretimi ölçülmedi.");
line("- manual-source insan adımı gerektirir. redirect ve identity-unverified kaynağın güvenli biçimde açılamadığını bildirir. rate-limited karar kartı geldikten sonraki okumayı da etkileyebilir.");
line("");
line("## 100 sorunun dökümü");
for (const [k,label] of Object.entries(groups)) {
    line("");
    line("### " + label);
    table(["Kod","Soru","Hedef","Öneriler","Yapılandırılmış sonuç · ms · eşleşme sırası"],
        questions.filter(q=>q.id[0]===k).map(q=>{
            const r = tests.find(t=>t.id===q.id)?.result;
            return [q.id,q.question,q.targets.join(", "),q.plan.sources.join(", ") || q.plan.status,
                q.ids.length>1 ? q.ids.join(" + ") : !r ? "Ölçülmedi" :
                [r.status + " (" + r.count + " kayıt)",r.ms,r.rank ?? (r.excerpt===false && r.count ? "künye" : "—")].join(" · ")];
        }));
}
line("## Yapılandırılmış istekler");
table(["Kod","Sorgu","Filtre","İşaret","Okunan karar kimlikleri"],tests.map(t=>[t.id,t.search.query,
    Object.keys(t.search.filters).length ? JSON.stringify(t.search.filters) : "—", t.terms,
    t.result?.reads?.map(r=>{
        const id = r.key.match(/^bedesten:(\d+)$/)?.[1];
        return !r.valid ? r.key + " (" + (r.code ?? "eksik kanıt") + ")" :
            id ? "[" + r.key + "](https://mevzuat.adalet.gov.tr/ictihat/" + id + ")" : r.key;
    }).join(", ") || "—"]));
const base = join(dir, "hukuk-mcp-kalite-100");
writeFileSync(base + ".md", lines.join("\n"));
writeFileSync(base + ".json", JSON.stringify({meta,...results}, null, 2));
console.log(lines.slice(0,12).join("\n"));
