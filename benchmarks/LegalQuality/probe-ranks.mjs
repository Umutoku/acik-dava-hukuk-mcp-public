import { probes } from "./dataset.mjs";
import { matches } from "./score.mjs";
import { hit } from "./institution-hit.mjs";

const articles = probes("articles"), courts = probes("courts"), others = probes("other");
export function assess(id, data, read) {
    const cards = data.cards ?? [];
    const law = articles.find(t=>t.id===id);
    const ruling = courts.find(t=>t.id===id);
    const other = others.find(t=>t.id===id);
    const isExact = law || /^(M1[123]|I(09|1[0-5])|T1[12]|S13|V12)$/.test(id);
    const basis = isExact ? "identifier" : "terms";
    const records = cards.map(c=>c.document);
    let index;
    if (law) {
        const direct = data.runs?.find(r=>r.source==="kanun")?.article?.address;
        const found = records.filter(r=>r.source==="kanun");
        index = records.findIndex(r=>r.source==="kanun" &&
            r.esasNo+" "+(r.details?.article ?? (found.length===1 ? direct : ""))===law.search.query);
    } else if (ruling) {
        index = read?.text && matches(read.text,ruling.terms) ? records.findIndex(r=>r.id===read.id) : -1;
    } else {
        index = records.findIndex(r=>r.source===other.search.source && hit(other,r));
    }
    const target = (law ?? ruling ?? other).search.source;
    const run = data.runs?.find(r=>r.source===target);
    const observable = ruling ? !!read?.text : !!run && ["ok","no-results","page-filter-empty","article-not-found"].includes(run.status);
    return {id,basis,rank:index<0 ? null : index+1, observable:observable || index>=0};
}
export function needsDecision(ids) { return ids.some(id=>courts.some(t=>t.id===id)); }
