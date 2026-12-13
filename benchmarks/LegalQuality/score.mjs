export function normalize(value) {
    return String(value ?? "").toLocaleLowerCase("tr").replaceAll("ı", "i")
        .normalize("NFD").replace(/\p{M}/gu, "").replace(/[^\p{L}\d]+/gu, " ").trim();
}

export function matches(value, terms) {
    const words = normalize(value).split(" ");
    return normalize(terms).split(" ").every(term => term &&
        words.some(word => /^\d+$/.test(term) ? term === word : word.startsWith(term)));
}

export function articleMatch(search, data, terms) {
    const [law, address] = search.query.split(" madde ");
    return data.sources?.[0]?.esasNo === law && data.article?.address === "madde " + address &&
        matches(data.article.text, terms);
}
