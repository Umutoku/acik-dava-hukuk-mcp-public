import { dataset } from "./dataset.mjs";

export function routing(expected, candidates) {
    const ranks = expected.map(source => candidates.indexOf(source) + 1);
    return {
        top: ranks.includes(1),
        any: ranks.some(r => r > 0),
        all: ranks.every(r => r > 0),
        top3: ranks.every(r => r > 0 && r <= 3)
    };
}

export function timing(values) {
    if (values.length === 0) return "—";
    const sorted = [...values].sort((a, b) => a - b);
    const percentile = p => sorted[Math.ceil(p * sorted.length) - 1];
    return [percentile(.50), percentile(.95), sorted.at(-1)].join(" / ");
}

function byId(rows) {
    const map = new Map(rows.map(row => [row.id, row]));
    if (map.size !== rows.length) throw Error("Yinelenen ölçüm. Her çalışma için ayrı çıktı dizini kullanın.");
    return map;
}

export function evaluate(plans, live, natural) {
    const { all, single } = dataset();
    const planned = byId(plans);
    const requests = byId(single);
    const measured = byId(live.filter(p => p.id));
    const citations = live.filter(p => p.citation);
    const questions = all.map(({ id, ids, question }) => {
        const plan = planned.get(id);
        const targets = [...new Set(ids.map(key => requests.get(key).search.source))];
        const evidence = ids.map(key => measured.get(key));
        const complete = evidence.every(Boolean);
        return { id, question, ids, targets, plan, route: routing(targets, plan.sources),
            actionable: routing(targets, plan.planned).all, complete,
            records: complete && evidence.every(e => e.count > 0),
            hit: complete && evidence.every(e => e.rank > 0) };
    });
    const tests = single.map(p => ({ ...p, result: measured.get(p.id) }));
    const paired = natural.map(p => {
        const ref = measured.get(p.id);
        if (!ref || p.target.source !== requests.get(p.id).search.source) throw Error(p.id);
        return { ...p, status: p.same ? ref.status : p.status, count: p.same ? ref.count : p.count,
            curated: ref.count, curatedStatus: ref.status };
    });
    byId(paired);
    if (planned.size !== questions.length || measured.size !== tests.filter(t => t.result).length)
        throw Error("Bilinmeyen soru numarası");
    return { questions, tests, citations, paired };
}
