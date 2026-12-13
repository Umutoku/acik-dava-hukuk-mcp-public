import { matches } from "./score.mjs";

export function hit({ id, terms }, record) {
    const d = record.details ?? {};
    switch (id) {
        case "M11": return d.issueNumber === terms && record.decisionDate === "2026-11-03";
        case "M12": return record.esasNo === terms;
        case "M13": return d.reportNumber === terms;
        case "M15": return d.enactment === "7251" && matches(record.text, terms);
        case "I10": case "I15": return record.esasNo === terms;
        case "I11": case "I12":
            return d.ikn === terms && d.noticeType === (id === "I11" ? "on-ilan" : "ilk-ilan");
        case "V10": case "V11": return matches(d.documentKind + " " + record.decisionDate, terms);
        case "V12": return d.documentNumber === terms;
        case "T10": return d.issueNumber === terms && !!d.matchPages;
        case "T11": case "T12": case "I09": case "I13": case "I14": case "S13":
            return record.kararNo === terms;
        default: return matches([record.title, record.text, d.excerpt].join(" "), terms);
    }
}
