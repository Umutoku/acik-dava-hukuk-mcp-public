import assert from "node:assert/strict";
import { dataset } from "./dataset.mjs";
import { session } from "./stdio.mjs";

const [, , exe, state] = process.argv;
const { single, all } = dataset();
const combined = all.filter(q=>q.ids.length>1);

await session(exe,state,[],async call=>{
    async function plan(query, scope={}) {
        const {data,error}=await call("public_source_list",{query,...scope});
        assert.equal(error,null,query);
        assert.equal(data.networkRequested,false);
        return data;
    }

    for (const q of combined) {
        const p = await plan(q.question);
        for (const id of q.ids) {
            const source = single.find(t=>t.id===id).search.source;
            const branch = p.candidates.find(c=>c.source===source);
            assert.ok(branch,q.id+" "+source);
            if (source==="ekap-bulletin") {
                assert.equal(branch.mode,"local-document");
                assert.ok(branch.requiredInput && !branch.nextArguments);
            } else if (q.id==="X05" && source==="tbmm-tutanak") {
                assert.ok(!branch.nextArguments);
                assert.match(branch.requiredInput,/from.+to/u);
            } else {
                assert.ok(branch.nextArguments?.query,q.id+" "+source);
            }
        }
        if (q.id==="X09" || q.id==="X11") {
            const [law, ruling] = p.arguments.searches;
            assert.equal(law.query, q.id==="X09" ? "indirim" : "seçimlik haklar");
            assert.equal(law.filters.searchIn, "content");
            assert.equal(ruling.query, q.id==="X09" ? "katma değer vergisi" : "ayıplı mal");
        }
        if (q.id==="X04") {
            const [current,prior] = p.arguments.searches;
            assert.equal(current.query,"6100 madde 127");
            assert.equal(prior.query,current.query);
            assert.deepEqual(current.filters,{});
            assert.equal(prior.filters.effectiveOn,"2020-07-28");
        }
        if (q.id==="X05") {
            assert.deepEqual(p.arguments.searches.map(s=>s.query),["2/2239","143"]);
            const dates = {from:"2024-06-01",to:"2024-08-31"};
            const resolved = await plan(q.question,dates);
            const minutes = resolved.arguments.searches.find(s=>s.source==="tbmm-tutanak");
            assert.equal(minutes.query,"öğretmenlik mesleği");
            assert.deepEqual(minutes.filters,dates);
            assert.equal(resolved.arguments.searches.length,3);
        }
    }
    for (const [subject,expected] of [
        ["Konut kiralarında artışa ilişkin kanun hükmünü getirir misin?", "6098"],
        ["Aşırı düşük teklif için kanun maddesi", "4734"],
        ["İş Kanunu’nda fazla mesai hangi madde?", "4857"],
        ["Tüketicinin ayıplı hizmetle ilgili kanun maddesini bul", "6502"]
    ]) {
        const p = await plan(subject);
        const law = p.candidates.find(c=>c.source==="kanun");
        assert.equal(law.nextArguments?.filters.lawNumber,expected,subject);
        assert.match(law.scopeWarning,/lawNumber/u);
    }
    for (const term of ["hariç","olmayan","işveren","istisna","aleyhine","2020"]) {
        const q = "Konut kira artışı "+term+" kanun maddesi";
        const p = await plan(q);
        const input = p.arguments.searches.find(s=>s.source==="kanun");
        assert.ok(input.query.includes(term),q);
        assert.equal(input.filters.lawNumber,undefined);
    }
    const limitation = await plan(single.find(t=>t.id==="T04").question);
    assert.equal(limitation.arguments.searches[0].query, "zamanaşımı");
    assert.equal(limitation.arguments.searches[0].filters.lawNumber, "6502");
    const explicit = await plan("2886 sayılı Kanun kapsamında pazarlık usulü ihale");
    assert.equal(explicit.arguments.searches[0].filters.lawNumber,"2886");
    console.log("Mixed plan checks OK",combined.length,"compound questions, partial inputs, explicit and suggested scopes");
});
