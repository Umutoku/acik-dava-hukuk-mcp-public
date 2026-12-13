import assert from "node:assert/strict";
import test from "node:test";
import { original, reserved } from "./frozen.mjs";
import { confusion, rankSummary, directAssessment, topicAddresses, planDelta } from "./relevance.mjs";
import { assess } from "./probe-ranks.mjs";

test("İki soru kümesi sabit, kodlar ve doğrudan sorular ayrı",()=>{
    assert.equal(new Set([...original.all.map(q=>q.id),...reserved.map(q=>q[0])]).size,136);
});
test("Eksik sonuç yanlış veya doğru sayılamaz",()=>{
    const rows=[true,false,null].flatMap(reference=>[true,false,null].map(prediction=>({prediction,reference})));
    assert.deepEqual(confusion(rows),{tp:1,tn:1,fp:1,fn:1,unknown:5});
    assert.deepEqual(rankSummary([1,2,3,4,null].map(rank=>({observable:true,rank})).concat([{observable:false}])),
        {total:6,observable:5,unknown:1,first:1,top3:3,later:1,miss:1});
});
test("M07 sözcük denetimi ile madde isabeti ayrı kalır",()=>{
    const row={id:"M07",status:"ok",rank:null,law:"6100",address:"madde 371"};
    const a=directAssessment("6100 madde 371",row);
    assert.match(a.note,/bozar/);
    assert.equal(a.prediction,false);
    assert.equal(a.reference,true);
    assert.equal(directAssessment("6100 madde 371",{...row,status:"blocked"}).reference,null);
    assert.equal(directAssessment("6100 madde 371",{...row,law:"213"}).reference,false);
});
test("Eksik adres listesinde konum uydurulmaz",()=>{
    const row={status:"ok",count:2,locations:["madde 1","madde 2"],lawNumbers:["6100","6100"]};
    assert.equal(topicAddresses("6100 madde 2",row).rank,2);
    assert.equal(topicAddresses("6100 madde 2",{...row,count:3}).observable,false);
});
test("Özet kartı veya açılamayan karar metin kanıtı sayılmaz",()=>{
    const data={runs:[{source:"yargitay",status:"ok"}],cards:[{document:{id:"bedesten:1"}}]};
    assert.equal(assess("S10",data).observable,false);
    assert.equal(assess("S10",data,{id:"bedesten:1",text:"İşe iade"}).rank,1);
    assert.equal(assess("S10",data,{id:"bedesten:2",text:"İşe iade"}).rank,null);
});
test("Karma soruda tek kaynak tam kabul edilmez",()=>{
    const old={sources:["a","b"],searches:[{source:"a"},{source:"b"}]};
    const result=planDelta({id:"X"},["a","b"],old,{...old,searches:[{source:"a"}]});
    assert.equal(result.status,"worse");
    assert.equal(result.candidate,1);
});
