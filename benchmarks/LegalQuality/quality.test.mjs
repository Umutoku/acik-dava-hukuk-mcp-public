import test from "node:test";
import assert from "node:assert/strict";
import { dataset, probes } from "./dataset.mjs";
import { evaluate, routing, timing } from "./metrics.mjs";
import { articleMatch, matches } from "./score.mjs";

test("100 benzersiz soru, 88 arama ve 12 bileşik plan", () => {
    const { single, all } = dataset();
    assert.equal(single.length, 88);
    assert.equal(all.length, 100);
    assert.equal(new Set(single.map(p => JSON.stringify(p.search))).size, 88);
    for (const p of single) {
        assert.match(p.id, /^[MKIVST]\d{2}$/);
        assert.ok(p.terms.length && p.search.query.length && p.search.source.length);
        assert.equal(p.search.page, 1);
    }
    for (const p of all.filter(q => q.id.startsWith("X"))) {
        assert.ok(new Set(p.ids).size >= 2);
    }
});

test("Sayı sınırı ve Türkçe karakterler", () => {
    assert.ok(matches("İŞÇİNİN kIDEM tazminatını", "işçi kıdem tazminat"));
    assert.ok(matches("HAKSIZ REKABET", "haksız rekabet"));
    assert.ok(!matches("Madde 3440", "madde 344"));
    assert.ok(!matches("Madde 344", "kira bedel"));
    assert.ok(!matches("kira", "kira bedel"));
});

test("Madde doğrulamasında başka kanun, yanlış adres ve yalnız başlık sayılmaz", () => {
    const { search, terms } = probes("articles")[0];
    const data = { sources: [{ esasNo: "6098", title: "Kira bedeli" }],
        article: { address: "madde 344", text: "Kira bedelinin belirlenmesi" } };
    assert.ok(articleMatch(search, data, terms));
    assert.ok(!articleMatch(search, { ...data, sources: [{ esasNo: "6100" }] }, terms));
    assert.ok(!articleMatch(search, { ...data, article: { ...data.article, address: "madde 3440" } }, terms));
    assert.ok(!articleMatch(search, { ...data, article: { ...data.article, text: "" } }, terms));
});

test("Tek kaynak isabeti birleşik sorunun tamamını karşılamaz", () => {
    assert.deepEqual(routing(["aym-norm", "kanun"], ["kanun"]),
        { top: true, any: true, all: false, top3: false });
    assert.deepEqual(routing(["kanun"], ["a", "b", "c", "kanun"]),
        { top: false, any: true, all: true, top3: false });
    assert.ok(!routing(["yargitay"], ["bedesten"]).all);
});

test("Eksik sorgu ve yalnız künye ayrı kalır, tekrarlar reddedilir", () => {
    const plans = dataset().all.map(q => ({ id: q.id, sources: [], planned: [] }));
    const record = { id: "M01", count: 1, rank: null };
    const { questions } = evaluate(plans, [record], []);
    const m = questions.find(q => q.id === "M01");
    assert.ok(m.complete && m.records && !m.hit);
    const x = questions.find(q => q.id === "X01");
    assert.ok(!x.complete && !x.records && !x.hit);
    assert.throws(() => evaluate(plans, [record, record], []), /Yinelenen/);
});

test("Süre yüzdelikleri en yakın üst sırayı kullanır", () => {
    assert.equal(timing([]), "—");
    assert.equal(timing(Array.from({length:20}, (_,i)=>20-i)), "10 / 19 / 20");
});
