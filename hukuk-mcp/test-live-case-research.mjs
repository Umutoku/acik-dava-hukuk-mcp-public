import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { once } from "node:events";
import { createInterface } from "node:readline";
import { resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

const [, , assembly, stateDirectory, mode] = process.argv;
const selfTest = assembly === "--self-test" && !stateDirectory;
assert.ok(selfTest || (assembly && stateDirectory && (!mode || mode === "--narrow")),
    "Usage: node test-live-case-research.mjs ASSEMBLY STATE_DIRECTORY [--narrow] or --self-test");

const phrase = mode === "--narrow" ? "kira bedelinin tespiti" : "kira bedeli";
const topic = "Yargıtay " + phrase;
const approvedSearch = { source: "yargitay", query: phrase, page: 1, filters: {} };
const knownDecision = "bedesten:1239772300";
const statuteTargets = [
    { number: "6100", alias: "HMK", article: "371" },
    { number: "6100", alias: "HMK", article: "370" },
    { number: "6098", alias: "TBK", article: "344" }
];
const statuteIdentifier = ({ number, article }) => number + " madde " + article;
const approveSearch = value => ["--approve-search", JSON.stringify(value)];
const spaceBedestenCalls = () => delay(2300);

async function session(extra, run) {
    const server = spawn("dotnet", [resolve(assembly), "--state-directory", resolve(stateDirectory),
        ...approveSearch(approvedSearch), ...extra], { stdio: ["pipe", "pipe", "inherit"] });
    const exited = once(server, "exit");
    const lines = createInterface({ input: server.stdout })[Symbol.asyncIterator]();
    const deadline = setTimeout(() => server.kill(), 90_000);
    let id = 0;
    const send = message => server.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");

    async function request(method, params) {
        send({ id: ++id, method, params });
        const line = await lines.next();
        assert.equal(line.done, false, "No response to " + method);
        const response = JSON.parse(line.value);
        assert.equal(response.id, id);
        assert.ok(response.result, JSON.stringify(response.error));
        return response.result;
    }

    try {
        await request("initialize", {
            protocolVersion: "2025-11-25", capabilities: {},
            clientInfo: { name: "case-research-acceptance", version: "1" },
        });
        send({ method: "notifications/initialized" });
        const result = await run(async (name, args, expectedError) => {
            const response = await request("tools/call", { name, arguments: args });
            const data = JSON.parse(response.content[0].text);
            if (expectedError) {
                assert.equal(response.isError, true);
                assert.equal(data.code, expectedError);
            } else {
                assert.notEqual(response.isError, true, JSON.stringify({ name, code: data.code, retryAt: data.retryAt }));
                assert.deepEqual(response.structuredContent, data);
            }
            return data;
        });
        server.stdin.end();
        assert.equal((await exited)[0], 0);
        return result;
    } finally {
        clearTimeout(deadline);
        if (server.exitCode === null && server.signalCode === null) server.kill();
    }
}

function caseRecords(batch) {
    assert.equal(batch.status, "ok", JSON.stringify(batch.runs.map(({ source, status, retryAt }) => ({ source, status, retryAt }))));
    assert.ok(batch.cards.length > 0);
    assert.ok(batch.cards.every(card => Number.isFinite(card.relevance?.score) &&
        typeof card.relevance.basis === "string" && Array.isArray(card.relevance.signals)));
    return batch.cards.filter(({ document }) => /^bedesten:\d{1,20}$/u.test(document.id) &&
        [document.court, document.esasNo, document.kararNo, document.decisionDate].every(Boolean));
}

function visibleTopicPassage(text) {
    const compact = text.normalize().replace(/\s+/gu, " ");
    const match = /(?<![\p{L}\p{N}])k[iı]ra\s+bedel[\p{L}]+/iu.exec(compact);
    if (!match || match[0].length >= 12)
        return match?.[0];
    const after = compact.slice(match.index + match[0].length);
    const tail = /^(?:[.,!?;:]| [\p{L}]{1,24}(?![\p{L}]))/u.exec(after)?.[0];
    if (tail) return match[0] + tail;
    const before = compact.slice(0, match.index);
    const head = /(?<![\p{L}\p{N}])[\p{L}]{1,24} $/u.exec(before)?.[0];
    return head ? head + match[0] : undefined;
}

function citedStatute(text) {
    const compact = text.normalize().replace(/\s+/gu, " ");
    return statuteTargets.find(({ number, alias, article }) => {
        const law = `(?:${number}\\s+sayılı[^.;]{0,108}?|${alias}[’']?[\\p{L}]{0,5})`;
        const member = `(?:madde\\s+${article}(?![\\p{L}\\d/])|${article}(?![\\p{L}\\d])\\.?\\s+(?:[\\p{L}]+\\s+)?madd[\\p{L}]*)`;
        const reference = new RegExp(`(?<![\\p{L}\\d])${law}\\s+${member}`, "iu");
        return reference.test(compact);
    });
}

if (selfTest) {
    assert.equal(visibleTopicPassage("Kira bedeli tespitinde emsal arandı."), "Kira bedeli tespitinde");
    assert.equal(visibleTopicPassage("Burada kira bedeli."), "kira bedeli.");
    assert.equal(visibleTopicPassage("Bu kira bedeli"), "Bu kira bedeli");
    assert.equal(visibleTopicPassage("kira bedeli"), undefined);
    assert.equal(visibleTopicPassage("burada kira bedelinin incelemesi"), "kira bedelinin");
    assert.equal(visibleTopicPassage("İlgisiz karar metni."), undefined);
    assert.equal(statuteIdentifier(citedStatute("6100 sayılı Kanun’un 371. maddesi uygulanır.")), "6100 madde 371");
    assert.equal(citedStatute("6100 sayılı Kanun’un 3710. maddesi uygulanır."), undefined);
    console.log("Case research excerpt fixtures OK · exact words · sufficient passage length · statutory number boundary");
    process.exit(0);
}

const search = await session([], async call => {
    const plan = await call("public_source_list", { query: topic });
    const spelling = await call("public_source_list", { query: "Yargitay " + phrase });
    assert.equal(plan.networkRequested, false);
    assert.equal(spelling.networkRequested, false);
    assert.ok(plan.intents.includes("case-law"));
    assert.deepEqual(spelling.candidates.map(row => row.source), plan.candidates.map(row => row.source));
    const plannedSearch = plan.arguments.searches.find(row => row.source === approvedSearch.source);
    assert.deepEqual(plannedSearch, approvedSearch);
    const args = { searches: [plannedSearch], maxPages: 1 };
    const batch = await call("public_search_batch", args);
    const records = caseRecords(batch);
    const known = mode === "--narrow" ? undefined : records.find(card => card.document.id === knownDecision);
    const card = known ?? records[0];
    assert.ok(card, "Arama sonucunda yerelde onaylanabilecek karar künyesi bulunamadı.");
    const handoff = card.document.nextAction;
    assert.equal(handoff.tool, "public_read");
    assert.equal(handoff.approvalFlag, "--approve-read");
    assert.equal(handoff.approvalArguments, card.document.id);
    assert.deepEqual(handoff.arguments, { id: card.document.id, offset: 0 });
    await call(handoff.tool, handoff.arguments, "needs-review");
    return { args, card, selection: known ? "known-public-fixture" : "first-readable-card", candidates: batch.cards.length };
});
await spaceBedestenCalls();

const { document: record, relevance } = search.card;
const extra = [record.nextAction.approvalFlag, record.nextAction.approvalArguments, ...statuteTargets.flatMap(target =>
    approveSearch({ source: "kanun", query: statuteIdentifier(target) }))];

await session(extra, async call => {
    const found = caseRecords(await call("public_search_batch", search.args)).find(card => card.document.id === record.id);
    assert.ok(found, "Onaylanan karar yeni oturumda arama sonucunda kalmadı.");
    assert.deepEqual(found.document.nextAction, record.nextAction);
    await spaceBedestenCalls();
    const opened = await call(found.document.nextAction.tool, found.document.nextAction.arguments);
    assert.equal(opened.source.id, record.id);
    assert.equal(opened.source.esasNo, record.esasNo);
    assert.equal(opened.source.kararNo, record.kararNo);
    assert.match(opened.source.sha256, /^[a-f0-9]{64}$/u);
    assert.ok(opened.text.length > 0);

    const decision = opened.citationVerifyArguments?.claims?.[0];
    assert.equal(decision?.identifier, record.id);
    assert.equal(decision.sha256, opened.source.sha256);
    const topicPassage = visibleTopicPassage(opened.text);
    const claim = topicPassage ? { ...decision, passage: topicPassage } : decision;
    const verified = await call("public_citation_verify", { claims: [claim] });
    assert.equal(verified.checks[0].status, "verified");
    const topicalEvidence = Boolean(topicPassage && verified.checks[0].passage);
    const contradiction = await call("public_citation_verify", {
        claims: [{ ...decision, kararNo: record.kararNo === "2999/999999" ? "2999/999998" : "2999/999999" }]
    });
    assert.equal(contradiction.checks[0].status, "conflict");
    assert.ok(contradiction.checks[0].fields.includes("kararNo"));
    const missingPassage = await call("public_citation_verify", {
        claims: [{ ...decision, passage: "Arama kabul denemesi için yazılan bu cümle karar gerekçesine ait değildir." }]
    });
    assert.ok(["conflict", "unresolved"].includes(missingPassage.checks[0].status));
    assert.ok(missingPassage.checks[0].fields.includes("passage"));

    const target = citedStatute(opened.text);
    let chain = { status: "not-attested-in-read-part" };
    if (target) {
        const statute = statuteIdentifier(target);
        const linked = await call("public_citation_verify", {
            claims: [decision, { key: "statute", kind: "statute", identifier: statute }],
            links: [{ from: decision.key, to: "statute" }]
        });
        const edge = linked.graph.links.find(item => item.from === decision.key && item.to === "statute");
        const law = linked.checks.find(check => check.claim.key === "statute");
        assert.ok(edge && law);
        if (edge.status === "verified") {
            assert.equal(law.status, "verified");
            assert.ok(edge.passage && edge.sourceUrl === opened.source.url);
        }
        chain = { status: edge.status, code: law.code ?? edge.code, retryAt: law.retryAt, statute, passageVerified: Boolean(edge.passage) };
    }

    console.log(JSON.stringify({
        status: "decision-verified",
        plannedSource: approvedSearch.source,
        orthography: "matched",
        candidates: search.candidates,
        selection: search.selection,
        relevance,
        id: record.id,
        url: record.url,
        characters: opened.totalCharacters,
        topicPassageVerified: Boolean(topicalEvidence),
        contradictoryMetadata: contradiction.checks[0].status,
        missingPassage: missingPassage.checks[0].status,
        chain
    }));
});
