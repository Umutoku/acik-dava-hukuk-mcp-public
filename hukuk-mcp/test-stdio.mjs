import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { once } from "node:events";
import { readFileSync } from "node:fs";
import { createInterface } from "node:readline";
import { resolve } from "node:path";

const assembly = resolve(process.argv[2] ?? "bin/Debug/net10.0/HukukMcp.dll");
const catalog = loadJson("../resmi-kaynak-katalogu.json");
const contracts = loadJson("../mcp-arac-sozlesmeleri.json");
const processUnderTest = spawn("dotnet", [assembly], {
    cwd: new URL("./", import.meta.url),
    stdio: ["pipe", "pipe", "inherit"],
});
const output = createInterface({ input: processUnderTest.stdout })[Symbol.asyncIterator]();
const exited = once(processUnderTest, "exit");
const timeout = setTimeout(() => processUnderTest.kill(), 10_000);
let requestId = 0;

function loadJson(relativePath) {
    return JSON.parse(readFileSync(new URL(relativePath, import.meta.url), "utf8"));
}

function send(message) {
    processUnderTest.stdin.write(JSON.stringify({ jsonrpc: "2.0", ...message }) + "\n");
}

async function request(method, params = {}) {
    const id = ++requestId;
    send({ id, method, params });
    const message = await output.next();
    assert.equal(message.done, false, `Missing response to ${method}`);
    const response = JSON.parse(message.value);
    assert.equal(response.id, id);
    assert.equal(response.jsonrpc, "2.0");
    return response;
}

try {
    assert.equal(contracts.length, 20);
    assert.equal(new Set(contracts.map(tool => tool.name)).size, contracts.length);
    assert.deepEqual(
        ["research", "private", "quotes"].map(profile => contracts.filter(tool => tool.profile === profile).length),
        [14, 4, 2],
    );

    const initialized = await request("initialize", {
        protocolVersion: "2025-11-25",
        capabilities: {},
        clientInfo: { name: "local-smoke-test", version: "1.0.0" },
    });
    assert.equal(initialized.result.serverInfo.name, "acik-dava-hukuk");
    send({ method: "notifications/initialized" });

    const listed = await request("tools/list");
    const active = contracts.filter(tool => tool.profile === "research" && tool.status.startsWith("implemented"));
    assert.deepEqual(listed.result.tools.map(tool => tool.name), active.map(tool => tool.name));
    for (const [index, expected] of active.entries()) {
        assert.deepEqual(listed.result.tools[index].inputSchema, expected.inputSchema);
        assert.deepEqual(listed.result.tools[index].outputSchema, expected.outputSchema);
        assert.equal(listed.result.tools[index].description, expected.description);
        for (const [key, value] of Object.entries(expected.annotations)) {
            assert.equal(listed.result.tools[index].annotations[key], value);
        }
    }
    const resourceList = await request("resources/list");
    const resourceUri = "ui://acik-dava/public-source-cards.html";
    assert.ok(resourceList.result.resources.some(resource => resource.uri === resourceUri));
    assert.equal(listed.result.tools.find(tool => tool.name === "public_cache_list")._meta.ui.resourceUri, resourceUri);
    const resources = await request("resources/read", { uri: resourceUri });
    const view = resources.result.contents[0];
    assert.equal(view.mimeType, "text/html;profile=mcp-app");
    assert.deepEqual(view._meta.ui.csp, { connectDomains: [], resourceDomains: [] });
    assert.match(view.text, /role="status"/);
    const cache = await request("tools/call", { name: "public_cache_list", arguments: {} });
    assert.deepEqual(JSON.parse(cache.result.content[0].text), []);
    assert.deepEqual(cache.result.structuredContent, { cards: [], total: 0, skipped: 0 });
    const registry = await request("tools/call", { name: "public_trade_registry_read", arguments: {} });
    assert.equal(registry.result.isError, true);
    assert.equal(JSON.parse(registry.result.content[0].text).code, "needs-review");

    const success = await request("tools/call", { name: "public_source_list", arguments: {} });
    assert.notEqual(success.result.isError, true);
    const result = JSON.parse(success.result.content[0].text);
    assert.deepEqual(result.directory.map(source => source.id), catalog.map(source => source.id));
    assert.deepEqual(result.sources.map(source => source.url), catalog.map(source => source.url));
    assert.equal(new Set(result.directory.map(source => source.id)).size, catalog.length);
    assert.ok(result.directory.every(source => new URL(source.url).protocol === "https:"));
    assert.deepEqual(result.directory.map(source => source.standaloneAccess), catalog.map(source => source.standaloneAccess));
    const liveIds = active.find(tool => tool.name === "public_search").inputSchema.properties.source.enum;
    assert.deepEqual(
        result.directory.filter(source => source.standaloneAccess === "approved-search").map(source => source.id).sort(),
        liveIds.filter(id => !catalog.some(source => source.id === id && source.standaloneAccess === "catalog-only")).toSorted(),
    );
    for (const id of ["epdk", "advertising-board", "hsk", "mkk", "borsa-istanbul", "tspb", "ysk", "kap", "uyap-esatis"]) {
        assert.ok(result.directory.some(source => source.id === id), `Missing source: ${id}`);
    }

    const invalid = await request("tools/call", { name: "public_source_list", arguments: { unexpected: true } });
    assert.equal(invalid.result.isError, true);
    const plan = async (query, intent, scope = {}) => {
        const { result: response } = await request("tools/call", {
            name: "public_source_list", arguments: { query, ...(intent ? { intent } : {}), ...scope }
        });
        assert.equal(response.isError, undefined);
        assert.deepEqual(response.structuredContent, JSON.parse(response.content[0].text));
        assert.equal(response.structuredContent.networkRequested, false);
        return response.structuredContent;
    };
    const casePlan = await plan("Yargıtay kira bedeli");
    assert.deepEqual(casePlan.candidates.map(item => item.source), ["yargitay", "yargitay-portal"]);
    assert.equal(casePlan.arguments.searches.find(item => item.source === "yargitay")?.query, "kira bedeli");
    assert.equal(casePlan.requiresSearchApproval, true);
    const approval = await request("tools/call", { name: "public_search_batch", arguments: casePlan.arguments });
    assert.equal(JSON.parse(approval.result.content[0].text).code, "needs-review");
    assert.equal((await plan("6098 madde 49")).arguments.searches[0].source, "kanun");
    assert.deepEqual((await plan("TBMM kira gerekçe")).candidates.map(item => item.source), ["tbmm-teklif", "tbmm-gerekce"]);
    assert.equal((await plan("vergi sirküler")).candidates[0].source, "gib");
    const tender = await plan("İKN 2026/2311312");
    assert.equal(tender.arguments.searches[0].query, "edevlet: 2026/2311312");
    assert.equal(new URL(tender.candidates[0].sourceUrl).hostname, "www.turkiye.gov.tr");
    assert.equal((await plan("2026/UM.IV-2866")).arguments.searches[0].source, "kik-decisions");
    const general = await plan("turizm ihale teklif tarihi");
    assert.deepEqual(general.intents, ["procurement"]);
    assert.equal(general.arguments, null);
    assert.deepEqual(general.candidates.map(item => item.mode), ["browser", "local-document", "browser"]);
    const euPlan = (await plan("32016R0679")).candidates[0];
    assert.equal(euPlan.nextTool, "public_eu_legislation_metadata");
    assert.deepEqual(euPlan.nextArguments, { identifier: "32016R0679" });
    assert.equal((await plan("genel bir konu")).status, "needs-context");
    const dateScope = { from: "2025-01-01", to: "2025-12-31" };
    const datedCase = await plan("Yargıtay kira bedeli", undefined, dateScope);
    const bedestenPlan = datedCase.candidates.find(candidate => candidate.source === "yargitay");
    const courtPlan = datedCase.candidates.find(candidate => candidate.source === "yargitay-portal");
    assert.equal(bedestenPlan.capabilities.dateFilters.scope, "returned-page");
    assert.equal(courtPlan.capabilities.dateFilters.scope, "official-query");
    assert.equal(bedestenPlan.capabilities.pagination.mode, "search-pages");
    assert.equal(bedestenPlan.capabilities.pagination.maxPage, 10);
    assert.equal(bedestenPlan.capabilities.evidence.readTool, "public_read");
    assert.deepEqual(datedCase.arguments.searches.map(search => search.filters), [dateScope, dateScope]);
    const historical = await plan("6100 madde 43", undefined, { effectiveOn: "2024-06-01" });
    assert.deepEqual(historical.arguments.searches.map(search => search.source), ["mevzuat-surum"]);
    assert.equal(historical.arguments.searches[0].filters.effectiveOn, "2024-06-01");
    assert.equal(historical.candidates[0].capabilities.pagination.mode, "single-page");
    assert.equal(historical.candidates[0].capabilities.dateFilters.scope, "effective-date");
    const unverifiedHistory = await plan("6098 madde 49", undefined, { effectiveOn: "2024-06-01" });
    assert.equal(unverifiedHistory.arguments, null);
    assert.ok(unverifiedHistory.candidates[0].scopeWarning);
    const datedTender = await plan("İKN 2026/2311312", undefined, dateScope);
    assert.equal(datedTender.arguments, null);
    assert.ok(datedTender.candidates[0].scopeWarning);
    const bulletinRange = { from: "2023-01-11", to: "2023-01-31" };
    const localBulletin = await plan("Kamu İhale Bülteni: 2023/22977", undefined, bulletinRange);
    assert.equal(localBulletin.arguments, null);
    assert.equal(localBulletin.candidates.length, 1);
    const bulletinAction = localBulletin.candidates[0].nextAction;
    assert.equal(bulletinAction.tool, "public_local_search");
    assert.deepEqual(bulletinAction.arguments, { query: "2023/22977", mode: "exact", bulletin: bulletinRange });
    assert.equal(bulletinAction.approvalFlag, "--public-index-manifest");
    assert.equal(localBulletin.candidates[0].capabilities.dateFilters.scope, "approved-local-editions");
    const tooWide = await plan("Kamu İhale Bülteni: turizm", undefined, dateScope);
    assert.equal(tooWide.candidates[0].nextAction, undefined);
    assert.ok(tooWide.candidates[0].scopeWarning);
    assert.equal((await plan("vergi sirküler", undefined, dateScope)).candidates[0].capabilities.dateFilters.scope, "selected-catalog");
    const rejected = await request("tools/call", {
        name: "public_source_list", arguments: { query: "örnek 12345678901" }
    });
    assert.equal(rejected.result.isError, true);
    assert.doesNotMatch(rejected.result.content[0].text, /12345678901/);
    const drafts = [
        { source: "bedesten", query: "kira", page: 2 },
        { source: "kanun", query: "6098 madde 49" },
        { source: "spk", query: "2026/86", filters: { bulletinText: "sermaye" } },
    ];
    const preview = await request("tools/call", { name: "public_search_refine",
        arguments: { searches: drafts, focus: "bedeli", mode: "narrow", maxPages: 3 } });
    const draft = JSON.parse(preview.result.content[0].text);
    assert.deepEqual(preview.result.structuredContent, draft);
    assert.equal(draft.arguments.maxPages, 3);
    assert.equal(draft.networkRequested, false);
    assert.deepEqual(draft.changes.map(item => item.changed), [true, false, true]);
    assert.deepEqual(draft.arguments.searches[0], { source: "bedesten", query: "kira bedeli", page: 1, filters: {} });
    assert.equal(draft.arguments.searches[1].query, "6098 madde 49");
    assert.equal(draft.arguments.searches[2].query, "2026/86");
    assert.equal(draft.arguments.searches[2].filters.bulletinText, "sermaye bedeli");
    assert.equal(draft.localApprovalArgs.length, 4);
    const expansion = async input => {
        const { result: reply } = await request("tools/call", { name: "public_search_refine", arguments: input });
        const data = JSON.parse(reply.content[0].text);
        assert.equal(reply.isError, undefined, JSON.stringify(data));
        assert.deepEqual(reply.structuredContent, data);
        assert.equal(data.networkRequested, false);
        return data;
    };
    const exactLaw = { source: "kanun", query: "6098 madde 49" };
    const startCase = { source: "bedesten", query: "kira tespit davası", page: 2, filters: { from: "2024-01-01" } };
    const expanded = await expansion({ searches: [startCase, exactLaw], mode: "expand", maxPages: 3 });
    assert.equal(expanded.arguments.searches[0].page, 2);
    assert.equal(expanded.arguments.maxPages, 3);
    assert.deepEqual(expanded.rounds.map(item => item.arguments.searches[0]), [
        { ...startCase, query: "kira bedelinin tespiti", page: 1 },
        { ...startCase, query: "kira bedeli tespiti", page: 1 }
    ]);
    assert.ok(expanded.rounds.every(round => round.arguments.searches.length === 1 && round.arguments.maxPages === 3));
    assert.deepEqual(expanded.preservedSources, ["kanun"]);
    assert.equal(expanded.localApprovalArgs.filter(item => item === "--approve-search-batch").length, 3);
    assert.deepEqual(JSON.parse(expanded.localApprovalArgs[3]), expanded.rounds[0].arguments);
    const topics = await expansion({ searches: [startCase, drafts[1], { source: "uyap-esatis", query: "Ankara taşınmaz" }],
        mode: "expand", topics: ["emsal kira bedeli", "hak ve nesafet", "hak ve nesafet"] });
    assert.deepEqual(topics.rounds.map(item => item.arguments.searches[0].query), ["emsal kira bedeli", "hak ve nesafet"]);
    assert.ok(topics.rounds.every(round => round.arguments.searches.length === 1));
    assert.ok(topics.preservedSources.includes("uyap-esatis"));
    assert.doesNotMatch(JSON.stringify(topics.localApprovalArgs), /uyap-esatis/);
    const privateExpansion = await request("tools/call", { name: "public_search_refine",
        arguments: { searches: [startCase], mode: "expand", topics: ["12345678901"] } });
    assert.equal(privateExpansion.result.isError, true);
    assert.doesNotMatch(privateExpansion.result.content[0].text, /12345678901/);
    const unapprovedBatch = await request("tools/call", { name: "public_search_batch", arguments: draft.arguments });
    assert.equal(JSON.parse(unapprovedBatch.result.content[0].text).code, "needs-review");
    assert.equal(unapprovedBatch.result.isError, true);
    const nationalSalesInput = { source: "uyap-esatis", query: "Ankara taşınmaz" };
    const mixed = [nationalSalesInput, drafts[0]];
    const mixedResponse = await request("tools/call", { name: "public_search_batch", arguments: { searches: mixed } });
    assert.notEqual(mixedResponse.result.isError, true);
    const mixedResult = JSON.parse(mixedResponse.result.content[0].text);
    assert.deepEqual(mixedResponse.result.structuredContent, mixedResult);
    assert.deepEqual(mixedResult.runs.map(run => run.status), ["manual-source", "needs-review"]);
    assert.deepEqual(mixedResult.refinement.candidates, []);
    assert.equal(mixedResult.refinement.executed, null);
    const invalidRefinement = await request("tools/call", { name: "public_search_batch",
        arguments: { searches: mixed, autoRefine: "true" } });
    assert.equal(JSON.parse(invalidRefinement.result.content[0].text).code, "invalid-parameters");
    const salesGuidance = mixedResult.runs[0].guidance;
    assert.equal(salesGuidance.sourceUrl, "https://esatis.uyap.gov.tr/");
    assert.equal(salesGuidance.instructions.helpUrl, "https://www.uyap.gov.tr/e-satis");
    assert.equal(salesGuidance.instructions.steps.length, 2);
    assert.deepEqual(salesGuidance.instructions.relatedLinks.map(link => link.url), ["https://www.ilan.gov.tr/ilan/tum-ilanlar?as=UYAP"]);
    assert.equal(mixedResult.runs[0].issueDraft, undefined);
    assert.ok(!JSON.stringify(mixedResult).includes(nationalSalesInput.query));
    const mixedPreview = await request("tools/call", { name: "public_search_refine",
        arguments: { searches: mixed, focus: "bedeli", mode: "narrow" } });
    const mixedDraft = JSON.parse(mixedPreview.result.content[0].text);
    assert.deepEqual(mixedDraft.changes.map(item => item.changed), [false, true]);
    assert.equal(mixedDraft.localApprovalArgs.length, 2);
    const yskBrowser = await request("tools/call", { name: "public_search_batch",
        arguments: { searches: [{ source: "ysk", query: "seçim itirazı" }, drafts[0]] } });
    assert.deepEqual(JSON.parse(yskBrowser.result.content[0].text).runs.map(run => run.status),
        ["manual-source", "needs-review"]);
    const duplicateSources = await request("tools/call", { name: "public_search_batch",
        arguments: { searches: [drafts[0], { ...drafts[0], query: "başka ifade" }] } });
    assert.equal(JSON.parse(duplicateSources.result.content[0].text).code, "invalid-parameters");
    const lawClaim = { key: "law", kind: "statute", identifier: "6098 madde 49" };
    const citation = await request("tools/call", { name: "public_citation_verify",
        arguments: { claims: [lawClaim], links: [{ from: "law", to: "law" }] } });
    const unchecked = JSON.parse(citation.result.content[0].text);
    assert.equal(unchecked.checks[0].status, "unresolved");
    assert.equal(unchecked.checks[0].code, "needs-review");
    assert.equal(unchecked.graph.links[0].code, "unverified-node");
    for (const args of [{ claims: [lawClaim, lawClaim] },
        { claims: [lawClaim], links: [{ from: "law", to: "missing" }] },
        { claims: [{ ...lawClaim, asOf: null }] },
        { claims: [{ ...lawClaim, identifier: "https://mevzuat.gov.tr" }] }]) {
        const invalidCitation = await request("tools/call", { name: "public_citation_verify", arguments: args });
        assert.equal(JSON.parse(invalidCitation.result.content[0].text).code, "invalid-parameters");
    }
    for (const [input, code] of [
        [{ source: "kanun", query: "6098" }, "needs-review"],
        [{ source: "yok-thesis", query: "258146" }, "needs-review"],
        [{ source: "yok-thesis", query: "258146", page: 2 }, "unsupported-filter"],
        [{ source: "yok-thesis", query: "başlık: karşılaştırmalı reklamlar" }, "needs-review"],
        [{ source: "yargitay", query: "kira", page: "2" }, "invalid-parameters"],
        [{ source: "yargitay-portal", query: "kira" }, "needs-review"],
        [{ source: "danistay-portal", query: "idari işlem", page: 2 }, "unsupported-filter"],
        [{ source: "uyap-emsal", query: "kira", filters: { effectiveOn: "2020-01-01" } }, "unsupported-filter"],
        [{ source: "kyb", query: "ak" }, "invalid-query"],
        [{ source: "resmigazete", query: "33413", filters: { supplement: 1 } }, "invalid-query"],
        [{ source: "resmigazete", query: "23359" }, "needs-review"],
        [{ source: "resmigazete", query: "2026-10-27", filters: { issueNumber: 33413, supplement: 1 } }, "needs-review"],
        [{ source: "tbmm-gerekce", query: "öğretmenlik mesleği" }, "invalid-query"],
        [{ source: "tbmm-teklif", query: "2/2239", filters: { period: 28 } }, "unsupported-filter"],
        [{ source: "tbmm-tutanak", query: "öğretmenlik mesleği", filters: { period: 28 } }, "needs-review"],
        [{ source: "tbmm-komisyon", query: "143", filters: { period: 20 } }, "invalid-query"],
        [{ source: "resmigazete-zincir", query: "6100 madde 346" }, "needs-review"],
        [{ source: "mevzuat-surum", query: "6100 madde 127" }, "invalid-query"],
        [{ source: "kanun", query: "temerrüt", filters: { lawNumber: "6098" } }, "invalid-query"],
        [{ source: "kik-decisions", query: "2026/UM.IV-2866" }, "needs-review"],
        [{ source: "ekap-tenders", query: "2026/1621650" }, "needs-review"],
        [{ source: "ekap-bulletin", query: "2026-11-26" }, "manual-source"],
        [{ source: "ekap-bulletin", query: "2026-11-26", filters: { procurementType: "hizmet" } }, "manual-source"],
        [{ source: "ekap-tenders", query: "2026/1621650", filters: { procurementType: "mal" } }, "unsupported-filter"],
        [{ source: "sayistay-audit", query: "Adalet Bakanlığı" }, "invalid-query"],
        [{ source: "sayistay-audit", query: "Adalet Bakanlığı", filters: { auditCategory: "genel-butce", auditYear: 2025 } }, "needs-review"],
        [{ source: "sayistay-daire", query: "kamu zararı", filters: { auditCategory: "belediye", auditYear: 2025 } }, "unsupported-filter"],
        [{ source: "spk", query: "2026/86", filters: { bulletinText: "sermaye artırımı" } }, "needs-review"],
        [{ source: "spk", query: "86" }, "invalid-query"],
        [{ source: "advertising-board", query: "373", page: 2 }, "unsupported-filter"],
        [{ source: "insurance", query: "66", filters: { bulletinSeries: "hakem-karar-dergisi" } }, "needs-review"],
        [{ source: "insurance", query: "66", filters: { bulletinText: "isim@example.org" } }, "invalid-query"],
        [{ source: "bedesten", query: "test@example.org" }, "invalid-query"],
        [{ source: "kanun", query: "6098", filters: { from: "2020-01-01" } }, "unsupported-filter"],
        [{ source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098" } }, "needs-review"],
        [{ source: "consumer-council", query: "toplantı 30" }, "needs-review"],
        [{ source: "competition-decisions", query: "24-27/653-272" }, "needs-review"],
        [{ source: "kvkk-decisions", query: "2022/1358" }, "needs-review"],
        [{ source: "kvkk-decisions", query: "a" }, "invalid-query"],
        [{ source: "gib", query: "193", filters: { lawNumber: "193" } }, "needs-review"],
        [{ source: "gib", query: "193", filters: { lawNumber: "abc" } }, "unsupported-filter"],
        [{ source: "btk", query: "2026/DK-ETD/217" }, "needs-review"],
        [{ source: "bddk", query: "11257" }, "needs-review"],
        [{ source: "epdk", query: "elektrik-tarife 7602" }, "needs-review"],
        [{ source: "kdk", query: "2017/2171" }, "needs-review"],
        [{ source: "tihek", query: "2025/124" }, "needs-review"],
        [{ source: "tbb", query: "2026/832" }, "needs-review"],
        [{ source: "hsk", query: "disiplin: 63 A-1" }, "needs-review"],
        [{ source: "rtuk", query: "2026/42/4" }, "needs-review"],
        [{ source: "seddk", query: "1399" }, "needs-review"],
        [{ source: "turkpatent", query: "cografi-isaret:233" }, "needs-review"],
        [{ source: "turkpatent", query: "sicil:3069" }, "needs-review"],
        [{ source: "consumer-council", query: "kararlar" }, "invalid-query"],
        [{ source: "masak", query: "yetkili-muesseseler" }, "needs-review"],
        [{ source: "masak", query: "yetkili-muesseseler", filters: { court: "Danıştay" } }, "unsupported-filter"],
        [{ source: "tcmb-payments", query: "2025-12-31", filters: { issueNumber: 33124 } }, "needs-review"],
        [{ source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098", articleFrom: "49", articleTo: "100" } }, "invalid-query"],
        [{ source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098", paragraph: 1 } }, "invalid-query"],
        [{ source: "uyap-mevzuat", query: "103273", filters: { lawNumber: "6098", documentText: "x@example.org" } }, "invalid-query"],
        [{ source: "bedesten", query: "kira", filters: { others: true } }, "invalid-parameters"],
        [{ source: "bedesten", query: "kira", filters: { searchIn: "content" } }, "unsupported-filter"],
        [{ source: "kanun", query: "beslenme", filters: { legislationType: "unknown" } }, "invalid-parameters"],
    ]) {
        const response = await request("tools/call", { name: "public_search", arguments: input });
        assert.equal(response.result.isError, true);
        assert.equal(JSON.parse(response.result.content[0].text).code, code);
    }
    for (const tool of contracts.filter(tool => !active.includes(tool))) {
        const denied = await request("tools/call", { name: tool.name, arguments: {} });
        assert.equal(denied.result?.isError === true || Boolean(denied.error), true, tool.name);
    }
    for (const [source, sourceUrl] of [
        ["yok-thesis", "https://tez.yok.gov.tr/UlusalTezMerkezi/"],
        ["ysk", "https://www.ysk.gov.tr/tr/karar/liste"],
        ["kap", "https://www.kap.org.tr/tr/bildirim-sorgu"],
        ["mkk", "https://www.mkk.com.tr/genel-mektuplar"],
        ["borsa-istanbul", "https://www.borsaistanbul.com/duyurular"],
        ["ilo", "https://normlex.ilo.org/"],
        ["wipo-lex", "https://www.wipo.int/en/web/wipolex/index"],
        ["congress-bills", "https://www.congress.gov/"],
        ["trade-registry-gazette", "https://www.ticaretsicilgazetesi.gov.tr/"],
        ["press-notices", "https://www.ilan.gov.tr/"],
        ["uyap-esatis", "https://esatis.uyap.gov.tr/"],
        ["ekap-direct-procurement", "https://ekap.kik.gov.tr/EKAP/YeniIhaleArama.aspx?dt=true&qs=1"],
        ["ekap-bulletin", "https://ekapv2.kik.gov.tr/"],
        ["eu-transposition", "https://eur-lex.europa.eu/collection/n-law/mne.html?locale=en"],
    ]) {
        if (!["yok-thesis", "ysk"].includes(source) && catalog.find(item => item.id === source)?.standaloneAccess !== "catalog-only") continue;
        const response = await request("tools/call", { name: "public_search", arguments: { source, query: "ilan" } });
        assert.equal(response.result.isError, true);
        const error = JSON.parse(response.result.content[0].text);
        assert.equal(error.code, "manual-source");
        const { instructions, localEvidence, ...guidance } = error.guidance;
        assert.deepEqual(guidance, { source, sourceUrl, action: "browser-link" });
        const localCommand = {
            "ilo": "ilo-ceacr-pdf-preview",
            "uyap-esatis": "uyap-sale-notice-preview",
            "ekap-direct-procurement": "ekap-direct-procurement-preview",
            "ekap-bulletin": "public_local_search",
            "eu-transposition": "public_local_search",
        }[source];
        if (localCommand) {
            assert.equal(localEvidence.command, localCommand);
            assert.ok(localEvidence.instruction.length > 20);
            assert.doesNotMatch(JSON.stringify(localEvidence), /ilan"|C:\\/);
        } else assert.equal(localEvidence, undefined);
        if (["uyap-esatis", "yok-thesis", "ysk"].includes(source)) {
            assert.equal(new URL(instructions.helpUrl).hostname, source === "uyap-esatis" ? "www.uyap.gov.tr" : new URL(sourceUrl).hostname);
            assert.equal(instructions.steps.length, 2);
        } else if (source === "ekap-bulletin") {
            assert.equal(new URL(instructions.helpUrl).hostname, "ekap.kik.gov.tr");
            assert.equal(instructions.steps.length, 1);
        } else if (source === "ekap-direct-procurement") {
            assert.equal(new URL(instructions.helpUrl).hostname, "dosyalar.kik.gov.tr");
            assert.equal(instructions.steps.length, 2);
            assert.equal(instructions.relatedLinks[0].url, "https://ekapv2.kik.gov.tr/ekap-dt/search");
        } else if (["ilo", "wipo-lex", "congress-bills"].includes(source)) {
            assert.ok(liveIds.includes(source));
            assert.equal(new URL(instructions.helpUrl).hostname, {
                ilo: "www.ilo.org", "wipo-lex": "www.wipo.int", "congress-bills": "www.loc.gov",
            }[source]);
            assert.equal(instructions.steps.length, 1);
            assert.equal(instructions.relatedLinks?.[0].url, {
                ilo: "https://www.csgb.gov.tr/diabgm/en/foreign-relations/uluslararasi-kuruluslar/",
                "congress-bills": "https://www.govinfo.gov/bulkdata/xml/BILLSTATUS",
            }[source]);
            if (source === "ilo") {
                assert.equal(instructions.relatedLinks[1].url,
                    "https://www.ilo.org/resource/conference-paper/ilc/ilc114/application-international-labour-standards-2026");
            }
        } else assert.equal(instructions, undefined);
    }
    const directive = { source: "eu-transposition", query: "32019l1937" };
    const directiveUrl = "https://eur-lex.europa.eu/legal-content/EN/NIM/?uri=CELEX:32019L1937";
    const directiveSearch = await request("tools/call", { name: "public_search", arguments: directive });
    assert.equal(JSON.parse(directiveSearch.result.content[0].text).guidance.sourceUrl, directiveUrl);
    const mixedDirectiveBatch = await request("tools/call", { name: "public_search_batch",
        arguments: { searches: [directive, { source: "canada-federal-law", query: "A-1" }] } });
    const mixedDirectiveRuns = JSON.parse(mixedDirectiveBatch.result.content[0].text).runs;
    assert.deepEqual(mixedDirectiveRuns.map(run => run.status), ["manual-source", "needs-review"]);
    assert.equal(mixedDirectiveRuns[0].guidance.sourceUrl, directiveUrl);
    for (const id of ["ilo:C087", "wipo-lex:111", "congress-bills:118hr815"]) {
        const response = await request("tools/call", { name: "public_read", arguments: { id } });
        assert.equal(response.result.isError, true);
        assert.equal(JSON.parse(response.result.content[0].text).code, "invalid-parameters");
    }
    for (const [query, code] of [["2026/109 | 2026-03-03", "needs-review"], ["yayım: 20260312", "invalid-query"]]) {
        const response = await request("tools/call", { name: "public_search", arguments: { source: "ysk", query } });
        assert.equal(JSON.parse(response.result.content[0].text).code, code);
    }
    for (const [input, code] of [
        [{ source: "uyap-esatis", query: "test@example.org" }, "invalid-query"],
        [{ source: "ysk", query: "seçim itirazı", page: 0 }, "invalid-parameters"],
        [{ source: "yok-thesis", query: "ilan", unexpected: true }, "invalid-parameters"],
    ]) {
        const response = await request("tools/call", { name: "public_search", arguments: input });
        const failure = JSON.parse(response.result.content[0].text);
        assert.equal(failure.code, code);
        assert.equal(failure.guidance, undefined);
        assert.ok(!JSON.stringify(failure).includes(input.query));
    }
    const afterManualSources = await request("tools/call", { name: "public_source_list" });
    assert.equal(JSON.parse(afterManualSources.result.content[0].text).directory.length, catalog.length);
    for (const [name, args, code] of [
        ["public_article_metadata", { articleId: "1633975" }, "needs-review"],
        ["public_eu_legislation_metadata", { identifier: "32016R0679" }, "needs-review"],
        ["public_court_metadata", { source: "hudoc-metadata", identifier: "43835/11 ENG" }, "needs-review"],
        ["public_official_preview", { source: "competition", identifier: "https://example.org/" }, "invalid-parameters"],
        ["public_official_preview", { source: "tcmb-rates", identifier: "2024-06-28 USD" }, "needs-review"],
        ["public_official_preview", { source: "kik-decision-copy", identifier: "a".repeat(64) }, "needs-review"],
        ["public_official_preview", { source: "kik-decision-copy", identifier: "a".repeat(62) + "&x" }, "invalid-parameters"],
        ["public_local_search", { query: "kira" }, "needs-review"],
        ["public_local_search", { query: "kira", mode: "automatic" }, "invalid-parameters"],
        ["public_local_search", { query: "kira", mode: "lexical", page: 4 }, "invalid-parameters"],
        ["public_local_search", { query: "kira", scope: "private" }, "invalid-parameters"],
    ]) {
        const response = await request("tools/call", { name, arguments: args });
        assert.equal(response.result.isError, true);
        assert.equal(JSON.parse(response.result.content[0].text).code, code);
    }

    processUnderTest.stdin.end();
    const [code] = await exited;
    assert.equal(code, 0);
    for (const args of [
        ["--state-directory"],
        ["--unknown", "untrusted-startup-marker"],
        ["--approve-search", '{"query":"untrusted-startup-marker"'],
        ["--approve-search", '{"source":"kanun","query":"6098"}'],
        ["--approve-search-batch", '{"searches":[{"source":"kanun","query":"6098"}],"maxPages":2}'],
        ["--approve-search-batch", '{"searches":[{"source":"kanun","query":"6098"}],"maxPages":20}'],
        ["--interactive-public-approval", "true"],
    ]) {
        const failure = spawnSync("dotnet", [assembly, ...args], { encoding: "utf8", input: "", timeout: 10_000, windowsHide: true });
        assert.ifError(failure.error);
        assert.equal(failure.status, 2);
        assert.equal(failure.stdout, "");
        assert.ok(failure.stderr.trim() && !failure.stderr.includes("untrusted-startup-marker"));
    }
    console.log(`stdio OK · ${catalog.length} sources · ${contracts.length} contracts · malformed startup and in-session recovery`);
} finally {
    clearTimeout(timeout);
    if (processUnderTest.exitCode === null && processUnderTest.signalCode === null) {
        processUnderTest.kill();
    }
}
