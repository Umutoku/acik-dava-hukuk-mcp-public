import { readFileSync } from "node:fs";

export function rows(name) {
    return readFileSync(new URL(name + ".txt", import.meta.url), "utf8").trim()
        .split(/\r?\n/).map(line => line.split("|"));
}
export function probes(name) {
    return rows(name).map(([id, query, terms, question, source = "kanun", filters = "{}"]) =>
        ({ id, terms, question, search: { source, query, page: 1, filters: JSON.parse(filters) } }));
}
export function dataset() {
    const single = ["articles", "courts", "other"].flatMap(probes);
    const multi = rows("mixed").map(([id, ids, question]) => ({ id, ids: ids.split(" "), question }));
    const all = [...single.map(p => ({ ...p, ids: [p.id] })), ...multi];
    if (new Set(all.map(p => p.id)).size !== 100 || new Set(all.map(p => p.question)).size !== 100 ||
        all.length !== 100 || all.some(p => !p.question || p.ids.some(id => !single.some(q => q.id === id))))
        throw Error("Soru kümesi geçersiz");
    return { single, all };
}
