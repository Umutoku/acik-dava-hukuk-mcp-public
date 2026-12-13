// A term hit, a matching locator and a human judgment answer different questions.
export function confusion(pairs) {
    const counts={tp:0,tn:0,fp:0,fn:0,unknown:0};
    for (const {prediction,reference} of pairs) {
        if (typeof prediction!=="boolean" || typeof reference!=="boolean") counts.unknown++;
        else if (reference) counts[prediction?"tp":"fn"]++;
        else counts[prediction?"fp":"tn"]++;
    }
    return counts;
}

export function rankSummary(rows) {
    const complete=rows.filter(r=>r.observable);
    const top=n=>complete.filter(r=>Number.isInteger(r.rank) && r.rank>0 && r.rank<=n).length;
    return {total:rows.length,observable:complete.length,unknown:rows.length-complete.length,
        first:top(1),top3:top(3),later:top(Infinity)-top(3),miss:complete.length-top(Infinity)};
}

export function directAssessment(expected, row) {
    const measured=!!row && row.status==="ok" && !!row.law && !!row.address;
    const address=measured && row.law+" "+row.address===expected;
    const prediction=measured ? row.rank===1 : null;
    let note;
    if (address && !prediction) {
        if(row.id==="M07") note="bozma / bozar";
        if(row.id==="V03") note="Pişmanlık ve ıslah başlığı madde gövdesinin önünde";
    }
    return {id:row?.id,observable:measured,rank:address?1:null,reference:measured?address:null,
        prediction,note};
}

export function topicAddresses(expected,row) {
    if (row.status!=="ok" || row.locations?.length!==row.count || row.lawNumbers?.length!==row.count)
        return {id:row.id,observable:false,rank:null};
    const at=row.locations.findIndex((address,index)=>row.lawNumbers[index]+" "+address===expected);
    return {id:row.id,observable:true,rank:at<0?null:at+1};
}

export function planDelta(question, targets, before, after) {
    const scope = row => {
        if(row.error) return null;
        const expected = [...new Set(targets)];
        if(expected.every(t=>row.searches.some(s=>s.source===t))) return 2;
        return expected.every(t=>row.sources.includes(t))?1:0;
    };
    const prior=scope(before),candidate=scope(after);
    const status=prior===null || candidate===null ? "unknown" : prior===candidate ?
        "same" : candidate>prior?"better":"worse";
    return {id:question.id,prior,candidate,status};
}
