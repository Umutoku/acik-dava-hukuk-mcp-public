import { readFileSync, writeFileSync } from "node:fs";
import assert from "node:assert/strict";
import { digest, reserved } from "./frozen.mjs";

const [, , input, output] = process.argv;
const {review} = JSON.parse(readFileSync(input,"utf8"));
assert.deepEqual(review.map(r=>[r.id,r.question,r.source,r.goal]),reserved);
const rows=review.map(({id,question,candidate})=>({id,question,
    requests:candidate.searches.map(s=>[s.source,s.query,s.filters]),
    pending:candidate.pending,error:candidate.error}));
const data=JSON.stringify(rows).replaceAll("<","\\u003c");
const html=`<!doctype html>
<html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'">
<title>Arama planlarını değerlendir · Açık Dava</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f3f4f0;color:#152e36;font:16px/1.5 system-ui,sans-serif}main{max-width:870px;margin:auto;padding:32px 20px}
header,nav,footer,.answers{display:flex;flex-wrap:wrap;align-items:center;gap:10px}header,nav,footer{justify-content:space-between}strong,small{color:#166953}h1{font:600 32px/1.18 Georgia,serif;margin:14px 0}
section{padding:clamp(18px,4vw,36px);background:white;border:1px solid #cdd7d2;border-radius:15px;margin:18px 0}
button,select,textarea{font:inherit;border:1px solid #9cb4ad;border-radius:8px;background:white;color:inherit;padding:9px 13px}
button,select{cursor:pointer}button[aria-pressed=true],.save{color:white;background:#12614f;border-color:#12614f}button:disabled{opacity:.5}
button:focus-visible,textarea:focus-visible,select:focus-visible{outline:3px solid #af6f23}
#plan{background:#edf5f2;border-left:4px solid #38796a;padding:14px;white-space:pre-wrap;overflow-wrap:anywhere;font:15px/1.6 ui-monospace,monospace;margin:8px 0 22px}
textarea{display:block;width:100%;margin-top:8px;min-height:85px}progress{width:100%;accent-color:#167460;height:11px}p{margin:10px 0 18px}small{font-size:14px}
</style>
<main><header><strong>Açık Dava · Arama planı incelemesi</strong><span id="count" role="status"></span></header>
<progress max="36" value="0"></progress>
<p>Soru için seçilen kaynağı, sorguyu ve filtreleri inceleyin. Belirsiz sorularda eksik bilginin istendiğini kontrol edin. Bu form yalnızca arama planını ölçer. Belge içeriği ve hukuki doğruluk ayrıca incelenmelidir.</p>
<nav><button id="prev">← Önceki</button><select aria-label="Soru seç" id="list"></select><button id="next">Sonraki →</button></nav>
<section><small id="code"></small><h1 id="question"></h1><b>Önerilen arama</b><div id="plan"></div>
<div class="answers" role="group" aria-label="Plan değerlendirmesi"></div>
<p><label>Gerekçe veya resmî bağlantı<textarea id="note" maxlength="1200" placeholder="Özel bilgi girmeyin."></textarea></label></p>
<button id="skip">Sonraki boş soruya git</button></section>
<footer><button id="restore">Yanıt dosyası aç</button><input type="file" id="file" accept=".json" hidden><button id="save" class="save">Yanıtları JSON olarak kaydet</button></footer>
<p><small id="help">Çevrimdışı çalışır. Yanıtlar bu sayfada tutulur. Kapatmadan önce dosyayı kaydedin. Dosya otomatik olarak paylaşılmaz.</small></p></main>
<script>
const rows=${data}, version="${digest(rows)}";
const get=id=>document.getElementById(id);
let index=0,answers=rows.map(r=>({id:r.id,choice:"",note:""}));
const labels=["Uygun","Uygunsuz","Belirsiz",""];
function update(){
 const n=answers.filter(a=>a.choice).length;
 get("count").textContent=n+" / "+rows.length+" değerlendirildi";
 document.querySelector("progress").value=n;
 answers.forEach((a,i)=>get("list").options[i].text=a.id+" · "+(a.choice||"Boş"));
 document.querySelectorAll(".answers button").forEach((b,i)=>b.setAttribute("aria-pressed",String(!!labels[i]&&answers[index].choice===labels[i])));
 get("skip").disabled=n===rows.length;
}
function show(i){
 index=i;
 const row=rows[i];
 get("code").textContent=row.id;
 get("question").textContent=row.question;
 const parts=row.requests.map(([src,q,f])=>src+"  ·  "+q+(Object.keys(f).length?"\\n"+JSON.stringify(f):""));
 if(row.pending.length)parts.push("Eksik bilgi istendi · "+row.pending.join(", "));
 get("plan").textContent=row.error||parts.join("\\n\\n")||"Arama veya açıklama isteği üretilmedi.";
 get("note").value=answers[i].note;
 get("list").selectedIndex=i;
 get("prev").disabled=i===0;get("next").disabled=i===rows.length-1;
 update();
}
rows.forEach(r=>get("list").add(new Option(r.id)));
labels.forEach(choice=>{
 const b=document.createElement("button");
 b.textContent=choice||"Seçimi kaldır";
 b.onclick=()=>{answers[index].choice=choice;update()};
 document.querySelector(".answers").append(b);
});
get("note").oninput=e=>answers[index].note=e.target.value;
get("prev").onclick=()=>show(index-1);get("next").onclick=()=>show(index+1);
get("list").onchange=e=>show(e.target.selectedIndex);
get("skip").onclick=()=>{for(let n=1;n<=rows.length;n++){const i=(index+n)%rows.length;if(!answers[i].choice)return show(i)}};
get("save").onclick=()=>{
 const a=document.createElement("a");
 a.href=URL.createObjectURL(new Blob([JSON.stringify({version,answers},null,2)],{type:"application/json"}));
 a.download="hukuk-mcp-insan-yanitlari.json";a.click();setTimeout(()=>URL.revokeObjectURL(a.href),3000);
};
get("restore").onclick=()=>get("file").click();
get("file").onchange=async e=>{
 const f=e.target.files[0];if(!f)return;
 try{
  if(f.size>500000)throw Error();
  const doc=JSON.parse(await f.text());
  if(doc.version!==version||!Array.isArray(doc.answers)||doc.answers.length!==rows.length||
      !doc.answers.every((a,i)=>a.id===rows[i].id&&labels.includes(a.choice)&&typeof a.note==="string"&&a.note.length<=1200))throw Error();
  if(answers.some(a=>a.choice||a.note)&&!confirm("Mevcut yanıtlar dosyadakilerle değiştirilsin mi?"))return;
  answers=doc.answers.map(({id,choice,note})=>({id,choice,note}));show(0);
  get("help").textContent="Dosya açıldı. Kapatmadan önce değişikliklerinizi kaydedin.";
 }catch{get("help").textContent="Bu dosya bu soru kümesine uygun değil. Mevcut yanıtlar korundu."}
 finally{e.target.value=""}
};
show(0);
</script></html>`;
writeFileSync(output,html,{flag:"wx"});
