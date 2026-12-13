import assert from "node:assert/strict";
import { session } from "./stdio.mjs";

const [, , exe, state] = process.argv;
const examples = [
    ["HMK 119", "kanun", "6100 madde 119"],
    ["HMK’nın 119. maddesi", "kanun", "6100 madde 119"],
    ["6100 m. 119", "kanun", "6100 madde 119"],
    ["HMK 1190", "kanun", "6100 madde 1190"],
    ["TBK m. 27", "kanun", "6098 madde 27"],
    ["TCK'nın 86. maddesi", "kanun", "5237 madde 86"],
    ["İİK 67", "kanun", "2004 madde 67"],
    ["VUK m. 3", "kanun", "213 madde 3"],
    ["İYUK 7", "kanun", "2577 madde 7"],
    ["TBK geçici madde 2", "kanun", "6098 geçici madde 2"],
    ["SGK’nın 2019/21 sayılı genelgesini getir", "sgk", "2019/21"],
    ["KVKK 2021/456 sayılı kararını göster", "kvkk-decisions", "2021/456"],
    ["TBMM 27. dönem 405 sıra sayılı komisyon raporu", "tbmm-komisyon", "405", {period:27}],
    ["2020 Ocak ve Şubat aylarında TBMM tutanaklarında bütçe ara", "tbmm-tutanak", "bütçe",
        {from:"2020-01-01",to:"2020-02-29"}],
    ["1 Haziran 1998 tarihli 23359 sayılı Resmî Gazete", "resmigazete", "1998-06-01", {issueNumber:23359}],
    ["2024/123456 İKN’li ihale", "ekap-tenders", "edevlet: 2024/123456"],
    ["Danıştay imar planı kararlarını getir", "danistay", "imar planı"],
    ["UYAP Emsal işe iade", "uyap-emsal", "işe iade"]
];
await session(exe, state, [], async call => {
    async function plan(query, scope={}) {
        const { data, error } = await call("public_source_list",{query,...scope});
        assert.equal(error,null,query);
        assert.equal(data.networkRequested,false);
        return data;
    }
    for (const [question, source, query, filters={}] of examples) {
        const p = await plan(question);
        assert.deepEqual(p.arguments?.searches.find(s=>s.source===source),{source,query,page:1,filters},question);
    }
    for (const [question, lawNumber, query] of [
        ["Konut kiramı yenilerken kira artışının sınırı hangi kanunda?", "6098", "yenilenen kira dönemleri"],
        ["Kiracının tahliye taahhüdü hangi maddeye dayanır?", "6098", "boşaltmayı yazılı"],
        ["HMK'ya göre cevap dilekçesini verme süresi hangi maddede?", "6100", "cevap dilekçesini verme süresi"],
        ["Doğrudan temin için hangi kanuna bakmalıyım?", "4734", "doğrudan temin"],
        ["Kamu ihale sözleşmesinde mücbir sebepler hangi maddede sayılır?", "4735", "mücbir sebep"],
        ["KDV indiriminin kanuni dayanağı ne?", "3065", "vergi indirimi"],
        ["Mesafeli alışverişte cayma hakkımın yasal dayanağı nedir?", "6502", "mesafeli sözleşme"],
        ["Bozma sebepleri HMK'da hangi hükümde?", "6100", "bozma sebepleri"],
        ["İşveren derhal fesih hakkını hangi kanundan alır?", "4857", "işverenin haklı nedenle derhal fesih"],
        ["Bildirimsiz fesih hakkı işçi için hangi maddede?", "4857", "işçinin haklı nedenle derhal fesih"],
        ["Ayıplı hizmet hangi kanunda düzenlenir?", "6502", "ayıplı hizmet"],
        ["TBK kapsamında ayıplı mal hangi maddede?", "6098", "ayıplı mal"],
        ["Vergide pişmanlık ve ıslah için yasal düzenlemeyi bul.", "213", "pişmanlık ve ıslah"]
    ]) {
        const p = await plan(question);
        assert.deepEqual(p.arguments?.searches.find(s=>s.source==="kanun"),
            {source:"kanun", query, page:1, filters:{searchIn:"content", lawNumber}}, question);
        if (lawNumber === "4857") assert.ok(p.candidates.find(c=>c.source==="kanun").scopeWarning);
    }
    for (const question of ["İşçi ve işveren için derhal fesih hangi maddede?",
        "İşveren aleyhine derhal fesih hükümlerini bul.", "Tüm kanunlarda ayıplı mal ara.",
        "İşçi için derhal fesih olmayan durumlar hangi maddede?"]) {
        const planResult = await plan(question);
        assert.ok(!planResult.arguments?.searches.some(s=>s.filters.lawNumber), question);
    }
    for (const [query, lawNumber] of [
        ["TBK'da bağışlamanın geri alınması nasıl düzenleniyor?", "6098"],
        ["Kamu ihale sözleşmesinde fiyat farkı hangi kanunda düzenlenir?", "4735"],
        ["Mirasın reddi hangi kanun maddesinde açıklanır?", "4721"]
    ]) {
        const p = await plan(query);
        const candidate = p.candidates.find(c=>c.source==="kanun");
        assert.ok(candidate.scopeWarning);
        assert.deepEqual(candidate.nextArguments,{source:"kanun",query,page:1,filters:{searchIn:"topic",lawNumber}});
        const attempt = await call("public_search_batch", p.arguments);
        assert.equal(attempt.data.runs[0].status,"needs-review");
    }
    for (const query of ["TBK metnini getir", "Kira sözleşmesi ve miras hakkında tüm kanunları ara.",
        "Tüketici ve kişisel veriler hakkında hangi kanun var?", "Konut kiralarında depozito yönetmeliğini göster.",
        "TBK 49", "TBK ile TMK arasında seçim yapamıyorum."]) {
        const p=await plan(query);
        assert.ok(!p.arguments?.searches.some(s=>s.filters.searchIn==="topic"),query);
    }
    for (const [query, source, expected] of [
        ["Anayasa Mahkemesi bireysel başvurularında “toplantı hakkı” konulu karar bul.", "aym-individual", '"toplantı hakkı"'],
        ["Kişisel Verileri Koruma Kurulunun 2021 / 456 numaralı kararı", "kvkk-decisions", "2021/456"],
        ["Sosyal Güvenlik Kurumu 2020 / 21 genelgesini aç", "sgk", "2020/21"],
        ["Millî Eğitim Bakanlığının 26 DT 12345 doğrudan temin ilanı", "meb-direct-procurement", "26DT12345"],
        ["İKN 2024 / 123456 ihalesini getir", "ekap-tenders", "edevlet: 2024/123456"]
    ]) {
        const p=await plan(query);
        assert.equal(p.arguments?.searches.find(s=>s.source===source)?.query,expected,query);
    }
    for (const query of ["MEB doğrudan temin 26 DT 12345 ve 26 DT 12346",
        "Kişisel Verileri Koruma Kurulu 2021 / 123 ve 2022 / 321 kararları",
        "İKN 2024 / 1234 ve 2024 / 5678 ihalesini bul",
        "GİB VUK-123 / 2023-10 ve VUK-124 / 2023-11 sirküleri"]) {
        assert.equal((await plan(query)).arguments, null,query);
    }
    const constrained=await plan('Yargıtay kararlarında “kira bedeli” hariç tahliye ara');
    assert.ok(constrained.arguments.searches.every(r=>r.query.includes("hariç")));
    const paragraph = (await plan("HMK 119/1")).candidates[0];
    assert.ok(paragraph.scopeWarning);
    assert.equal(paragraph.nextArguments.query,"6100 madde 119");
    for (const query of ["HMK 119/1/2","TBK 49 ile TCK 86","HMK 119 ve 120", "HMK 119/0"]) {
        const p = await plan(query);
        assert.ok(!p.arguments?.searches.some(s=>s.query==="6100 madde 119" || s.query==="6098 madde 49"),query);
    }
    for (const query of ["KVKK 2021/123 ve 2022/123", "İKN 2023/456 ve 2023/789"])
        assert.equal((await plan(query)).arguments, null);
    for (const [query,word] of [["İşçi lehine fazla çalışma Yargıtay kararı","lehine"],
        ["2022 yılı kira bedeli Yargıtay kararı","2022"], ["Hakaret olmayan sözler Yargıtay kararı","olmayan"]])
        assert.ok((await plan(query)).arguments.searches[0].query.includes(word));
    assert.equal((await plan("Yargıtay kira bedeli",{intent:"case-law"})).arguments.searches[0].query,"kira bedeli");
    assert.equal((await call("public_source_list",{query:"HMK 119 12345678901"})).error,"invalid-parameters");
    console.log("Turkish queries OK", examples.length, "exact cases + law scopes, ambiguity, qualifications and privacy");
});
