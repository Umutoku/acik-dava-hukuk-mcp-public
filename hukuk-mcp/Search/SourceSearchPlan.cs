using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.SourcePlanningCapabilities;

namespace AcikDava.HukukMcp;

internal sealed partial class SourceSearchPlan(IEnumerable<OfficialSource> catalog)
{
    private const string CaseLaw = "case-law";
    private const string Legislation = "legislation";
    private const string Parliament = "parliament";
    private const string Procurement = "procurement";
    private const string Institutions = "institutions";
    private const string International = "international";
    private const string ApprovedSearch = "approved-search";
    private const string HukukMuhakemeleriKanunu = "6100";
    private const string UncoveredParagraph = "İstenen fıkra tarihsel kanıt kataloğunda bulunmuyor.";
    private const string SingleParliamentDocket = "Teklif sorgusu için bir esas numarası seçin.";
    private const string SeparateInstitutionQueries = "Her kurum için ayrı arama ifadesi girin.";
    private const string ProcureMetadata = "official-procurement-metadata";
    private const string BulletinPublisher = "Kamu İhale Bülteni";
    private static readonly string[] Intents = [CaseLaw, Legislation, Parliament, Procurement, Institutions, International];
    private readonly Dictionary<string, OfficialSource> sources = catalog.ToDictionary(source => source.Id, StringComparer.Ordinal);

    internal object Build(JsonElement arguments)
    {
        if (arguments.ValueKind != JsonValueKind.Object)
            throw Invalid();
        string? query = null;
        string? intent = null;
        string? from = null;
        string? to = null;
        string? effectiveOn = null;
        foreach (var argument in arguments.EnumerateObject())
        {
            if (argument.Value.ValueKind != JsonValueKind.String)
                throw Invalid();
            switch (argument.Name)
            {
                case "query" when query is null:
                    query = argument.Value.GetString();
                    break;
                case "intent" when intent is null:
                    intent = argument.Value.GetString();
                    break;
                case "from" when from is null:
                    from = argument.Value.GetString();
                    break;
                case "to" when to is null:
                    to = argument.Value.GetString();
                    break;
                case "effectiveOn" when effectiveOn is null:
                    effectiveOn = argument.Value.GetString();
                    break;
                default:
                    throw Invalid();
            }
        }
        var text = query?.Trim() ?? "";
        var typedProcurementLocator = LegacyTenderLocator.Parse(text) is not null ||
            ProcurementHandoffs.DecisionCopyIdentifier(text) is not null;
        if (!SearchRequest.IsPublicQuery(query) && !typedProcurementLocator || intent is not null && !Intents.Contains(intent))
            throw Invalid();
        ValidateDateFilters(intent, from, to, effectiveOn);

        var folded = SearchText.FoldTurkish(text);
        var terms = Words().Matches(folded).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);
        string[] intents = effectiveOn is not null ? [Legislation] : intent is null ? InferIntents(text, terms) : [intent];
        PlanCandidate[] recommendations = effectiveOn is not null
            ? [HistoricalCandidate(text, effectiveOn)]
            : intents.SelectMany(value => Recommend(value, text, terms))
                .DistinctBy(candidate => candidate.Source)
                .Select(candidate => ApplyDateRange(candidate, text, from, to))
                .ToArray();
        var searches = recommendations.Where(candidate =>
                candidate.NextTool == PublicCatalogServer.SearchTool && candidate.NextArguments.HasValue)
            .Select(candidate => candidate.NextArguments!.Value).ToArray();
        return new
        {
            status = recommendations.Length == 0 ? "needs-context" : "preview",
            networkRequested = false,
            intents,
            availableIntents = Intents,
            candidates = recommendations,
            arguments = searches.Length == 0 ? null : new { searches },
            requiresSearchApproval = searches.Length != 0
        };
    }

    private PlanCandidate HistoricalCandidate(string text, string effectiveOn)
    {
        var locator = NormalizeHistoricalLocator(text);
        var candidate = Candidate(LegislativeSources.History, locator.Query, IdentifierMode, filters: new(EffectiveOn: effectiveOn));
        if (candidate.NextArguments is not { } wire)
            return candidate;

        try
        {
            var selection = HistoryCatalog.Select(SearchRequest.Parse(wire));
            var coverage = new HistoricalCoverage(selection.Provision.Article, selection.Provision.Paragraph,
                selection.Original.EffectiveFrom, selection.ReviewedThrough);
            if (locator.Paragraph is not null && locator.Paragraph != coverage.Paragraph)
                return candidate with { NextArguments = null, HistoricalWindow = coverage, ScopeWarning = UncoveredParagraph };
            return candidate with { HistoricalWindow = coverage };
        }
        catch (ResearchFailure error)
        {
            return candidate with { NextArguments = null, ScopeWarning = error.Message };
        }
    }

    private static (string Query, string? Paragraph) NormalizeHistoricalLocator(string text)
    {
        var folded = SearchText.FoldTurkish(text);
        var match = TurkishStatuteLocator().Match(folded);
        if (!match.Success)
            match = CompactParagraphLocator().Match(folded);
        if (!match.Success)
            return (text, null);
        var law = match.Groups["law"].Success ? match.Groups["law"].Value : HukukMuhakemeleriKanunu;
        var kind = match.Groups["kind"].Success ? match.Groups["kind"].Value + " " : "";
        var paragraph = match.Groups["paragraph"];
        return ($"{law} {kind}madde {match.Groups["article"].Value}", paragraph.Success ? paragraph.Value : null);
    }

    private static void ValidateDateFilters(string? intent, string? from, string? to, string? effectiveOn)
    {
        if (from is not null && !SearchRequest.TryDate(from, out _) ||
            to is not null && !SearchRequest.TryDate(to, out _) ||
            SearchRequest.TryDate(from, out var start) && SearchRequest.TryDate(to, out var end) && start > end ||
            effectiveOn is not null && (from is not null || to is not null ||
                intent is not (null or Legislation) || !SearchRequest.TryDate(effectiveOn, out _)))
            throw Invalid();
    }

    private PlanCandidate ApplyDateRange(PlanCandidate candidate, string query, string? from, string? to)
    {
        if (from is null && to is null)
            return candidate;
        if (candidate.Source == ProcurementSources.Bulletin)
        {
            var topic = StripPublisher(query, BulletinPublisher);
            var action = topic == query ? null : ProcurementHandoffs.BulletinRange(topic, from, to);
            if (action is not null)
                return candidate with
                {
                    NextTool = action.Tool,
                    NextArguments = action.Arguments,
                    NextAction = action,
                    Capabilities = candidate.Capabilities with
                    {
                        DateFilters = new("approved-local-editions", ["from", "to"])
                    }
                };
        }
        if (!candidate.Capabilities.DateFilters.AllowsRange)
            return candidate with { NextArguments = null, NextAction = null, ScopeWarning = DateRangeUnavailable };
        if (candidate.NextTool != PublicCatalogServer.SearchTool || candidate.NextArguments is not { } wire)
            return candidate;

        var input = SearchRequest.Parse(wire);
        try
        {
            var request = input with { Filters = input.Filters with { From = from, To = to } };
            var datedWire = SearchBatchInput.ToWire(request);
            request = SearchRequest.Parse(datedWire);
            return candidate with
            {
                NextArguments = datedWire,
                Capabilities = Describe(sources[candidate.Source], candidate.Mode, request)
            };
        }
        catch (ResearchFailure error)
        {
            return candidate with { NextArguments = null, ScopeWarning = error.Message };
        }
    }

    private static string[] InferIntents(string query, HashSet<string> terms)
    {
        var matches = new List<string>();
        if (terms.Overlaps(["ictihat", "emsal", "yargitay", "danistay", "dava", "aym"]))
            matches.Add(CaseLaw);
        if (terms.Overlaps(["kanun", "madde", "mevzuat", "yonetmelik", "teblig"]) || LawNumber().IsMatch(query) ||
            terms.Contains("resmi") && terms.Contains("gazete"))
            matches.Add(Legislation);
        var procurement = terms.Overlaps(["ihale", "ihaleler", "ihalesi", "ekap", "ikn", "kik", "dtn", "edevlet"]) ||
            ProcurementSearchClient.DecisionNumber().IsMatch(query) || LegacyTenderLocator.Parse(query) is not null;
        if (terms.Overlaps(["tbmm", "tutanak"]) || (!procurement && terms.Overlaps(["teklif", "komisyon", "gerekce"])))
            matches.Add(Parliament);
        if (procurement)
            matches.Add(Procurement);
        if (terms.Overlaps(["kvkk", "rekabet", "gib", "vergi", "sirkuler", "ozelge", "kdk", "sgk", "spk"]))
            matches.Add(Institutions);
        if (terms.Overlaps(["aihm", "abad", "hudoc", "celex", "eur", "ecli", "antlasma", "antlasmasi", "uluslararasi"]) ||
            EurLexClient.IsEurLexId(CitationRequest.EurLexIdentifier(query)) ||
            InfoCuriaClient.IsInfoCuriaId(query.ToUpperInvariant()) || HudocMetadataClient.IsHudocMetadataId(query.ToUpperInvariant()) ||
            UnTreatyQuery(query) is not null)
            matches.Add(International);
        return matches.ToArray();
    }

    private IEnumerable<PlanCandidate> Recommend(string intent, string query, HashSet<string> terms) => intent switch
    {
        CaseLaw => CourtCandidates(query, terms),
        Legislation => LegislationCandidates(query, terms),
        Parliament => ParliamentCandidates(query, terms),
        Procurement => ProcurementCandidates(query, terms),
        Institutions => InstitutionCandidates(query, terms),
        International => InternationalCandidates(query, terms),
        _ => []
    };

    private PlanCandidate[] LegislationCandidates(string query, HashSet<string> terms)
    {
        if (!terms.Contains("resmi") || !terms.Contains("gazete"))
            return [Candidate(LegislativeSources.Law, query)];
        var suppliedDate = GazetteDate().Match(query);
        return suppliedDate.Success
            ? [Candidate(GazetteArchiveClient.Source, suppliedDate.Value, IdentifierMode)]
            : [Candidate(GazetteArchiveClient.Source, null, IdentifierMode,
                "Resmî Gazete yayım tarihi veya arşiv sayısı", PublicCatalogServer.SearchTool)];
    }

    private PlanCandidate[] ParliamentCandidates(string query, HashSet<string> terms)
    {
        const string rationale = "tbmm-gerekce";
        const string bills = "tbmm-teklif";
        if (Guid.TryParseExact(query, "D", out _))
            return [Candidate(rationale, query, IdentifierMode)];
        var dockets = ParliamentDocket().Matches(query).Select(match => match.Value).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        if (dockets is [var docket])
            return [Candidate(bills, docket, IdentifierMode)];
        if (dockets.Length > 1)
            return [Candidate(bills, null, IdentifierMode, SingleParliamentDocket, PublicCatalogServer.SearchTool)];
        if (terms.Contains("gerekce"))
            return [Candidate(bills, query), Candidate(rationale, null, IdentifierMode,
                "Teklif UUID’si", PublicCatalogServer.SearchTool)];
        return [Candidate(bills, query), Candidate(LegislativeSources.Committee, query), Candidate("tbmm-tutanak", query)];
    }

    private PlanCandidate[] InstitutionCandidates(string query, HashSet<string> terms)
    {
        var named = new List<(string Source, string Publisher)>();
        if (terms.Contains("kvkk"))
            named.Add((AgencyDecisionSearchClient.Kvkk, "KVKK"));
        if (terms.Contains("rekabet") && terms.Contains("kurumu"))
            named.Add((AgencyDecisionSearchClient.Competition, "Rekabet Kurumu"));
        if (terms.Contains("kdk"))
            named.Add((RightsDecisionSearchClient.Kdk, "KDK"));
        if (terms.Contains("gib"))
            named.Add((GibTaxSearchClient.Source, "GİB"));
        if (terms.Contains("sgk"))
            named.Add((LaborStandardsSearchClient.Sgk, "SGK"));
        if (terms.Contains("spk"))
        {
            var bulletin = StripSpkBulletinName(query);
            named.Add(terms.Overlaps(["bulten", "bulteni"]) || BulletinQuery.IsSpkIssue(bulletin)
                ? (BulletinSources.Spk, "SPK Bülteni")
                : (MarketPublicationSearchClient.SpkPrinciple, "SPK"));
        }

        if (named.Count > 1)
            return named.Select(item => Candidate(item.Source, null, nextTool: PublicCatalogServer.SearchTool) with
                { ScopeWarning = SeparateInstitutionQueries }).ToArray();
        if (named is [var publisher])
        {
            var locator = StripPublisher(query, publisher.Publisher);
            if (publisher.Source == LaborStandardsSearchClient.Sgk && locator.StartsWith("genelge ", StringComparison.OrdinalIgnoreCase))
                locator = "genelge:" + locator["genelge ".Length..].TrimStart();
            if (publisher.Source == MarketPublicationSearchClient.SpkPrinciple)
            {
                var explicitLocator = "i-SPK " + locator;
                if (MarketPublicationQuery.Parse(publisher.Source, locator) is null &&
                    MarketPublicationQuery.Parse(publisher.Source, explicitLocator) is not null)
                    locator = explicitLocator;
                return [Candidate(publisher.Source, locator, IdentifierMode, nextTool: PublicCatalogServer.SearchTool)];
            }
            if (publisher.Source == BulletinSources.Spk)
                return [Candidate(publisher.Source, StripSpkBulletinName(query), IdentifierMode, nextTool: PublicCatalogServer.SearchTool)];
            return [Candidate(publisher.Source, locator, nextTool: PublicCatalogServer.SearchTool)];
        }
        if (terms.Contains("rekabet"))
            return [Candidate(AgencyDecisionSearchClient.Competition, StripPublisher(query, "Rekabet Kurumu"))];
        if (terms.Overlaps(["vergi", "gib", "sirkuler", "ozelge"]))
            return [Candidate(GibTaxSearchClient.Source, query)];
        return [Candidate(AgencyDecisionSearchClient.Kvkk, query), Candidate(AgencyDecisionSearchClient.Competition, query),
            Candidate(GibTaxSearchClient.Source, query)];
    }

    private static string StripPublisher(string query, string publisher)
    {
        if (query.Length <= publisher.Length || !query.StartsWith(publisher, StringComparison.OrdinalIgnoreCase) ||
            query[publisher.Length] is not (' ' or ':'))
            return query;
        var searchTerms = query[publisher.Length..].TrimStart(' ', ':');
        return searchTerms.Length == 0 ? query : searchTerms;
    }

    private static string StripSpkBulletinName(string query) =>
        StripPublisher(StripPublisher(StripPublisher(query, "SPK Bülteni"), "SPK Bülten"), "SPK");

    private PlanCandidate[] CourtCandidates(string query, HashSet<string> terms)
    {
        var separator = query.IndexOfAny([' ', ':']);
        if (separator > 0 && SearchText.FoldTurkish(query[..separator]) is ("yargitay" or "danistay" or "aym"))
        {
            var phrase = query[(separator + 1)..].TrimStart(' ', ':');
            if (phrase.Length != 0)
                query = phrase;
        }
        if (terms.Contains("yargitay"))
            return [Candidate("yargitay", query), Candidate("yargitay-portal", query)];
        if (terms.Contains("danistay"))
            return [Candidate("danistay", query), Candidate("danistay-portal", query)];
        if (terms.Contains("aym"))
            return [Candidate("aym-norm", query), Candidate("aym-individual", query)];
        return [Candidate("bedesten", query), Candidate("uyap-emsal", query)];
    }

    private PlanCandidate[] ProcurementCandidates(string query, HashSet<string> terms)
    {
        if (ProcurementHandoffs.DecisionCopyIdentifier(query) is { } copyId &&
            ProcurementHandoffs.DecisionCopy(copyId) is { } copy)
            return [ProcurementCopyCandidate(copyId, copy)];
        if (StripPublisher(query, BulletinPublisher) != query)
            return [Candidate(ProcurementSources.Bulletin, null, LocalDocumentMode, "Seçili Kamu İhale Bülteni PDF’leri")
                with { SourceUrl = ProcurementSources.BulletinPortal }];
        if (LegacyTenderLocator.Parse(query) is not null)
            return [ProcurementSearchCandidate(ProcurementSources.TenderDetail, query)];
        if (EGovernmentBoardClient.Decision(query) is { } boardDecision)
            return [ProcurementSearchCandidate(ProcurementSources.Decisions,
                ProcurementSources.EGovernmentQueryPrefix + " " + boardDecision, ProcurementSources.EGovernmentBoardPortal)];
        if (ProcurementSearchClient.DecisionNumber().IsMatch(query))
            return [ProcurementSearchCandidate(ProcurementSources.Decisions, query)];
        var normalized = SearchText.FoldTurkish(query);
        var ikn = EGovernmentTenderClient.Registration(normalized) ?? TenderPrefix().Replace(normalized, "");
        if (ProcurementSearchClient.RegistrationNumber().IsMatch(ikn))
            return [ProcurementSearchCandidate(ProcurementSources.Tenders,
                ProcurementSources.EGovernmentQueryPrefix + " " + ikn, ProcurementSources.EGovernmentTenderPortal)];
        if (terms.Contains("kik") && terms.Contains("kurul"))
            return [Candidate(ProcurementSources.Decisions, null, IdentifierMode, "KİK kurul karar numarası")];
        return [Candidate(ProcurementSources.Tenders, null, BrowserMode, "Otomatik arama için tam İKN"),
            Candidate(ProcurementSources.Bulletin, null, LocalDocumentMode, "Seçili Kamu İhale Bülteni PDF’si"),
            Candidate("press-notices", null, BrowserMode)];
    }

    private PlanCandidate ProcurementCopyCandidate(string copyId, ResearchToolHandoff copy)
    {
        var candidate = Candidate(ProcurementSources.Decisions, null, IdentifierMode, nextTool: copy.Tool);
        var coverage = ResearchMessages.Get(ResearchMessages.ProcurementCopyCoverage);
        var evidence = candidate.Capabilities.Evidence with { Level = copy.Coverage, ReadTool = copy.Tool, TextAvailability = coverage };
        return candidate with
        {
            Source = ProcurementSources.DecisionCopy,
            Name = ResearchMessages.Get(ResearchMessages.ProcurementDecisionTitle),
            SourceUrl = OfficialInstitutionAddresses.OfficialPublicUrl(ProcurementSources.DecisionCopy, copyId),
            Scope = coverage,
            NextArguments = copy.Arguments,
            NextAction = copy,
            Capabilities = candidate.Capabilities with { Evidence = evidence }
        };
    }

    private PlanCandidate ProcurementSearchCandidate(string source, string query, string? sourceUrl = null)
    {
        var candidate = Candidate(source, query, IdentifierMode);
        var action = candidate.NextArguments is { } arguments
            ? ResearchToolHandoff.ForSearch(SearchRequest.Parse(arguments), ProcureMetadata)
            : null;
        return candidate with { SourceUrl = sourceUrl ?? candidate.SourceUrl, NextAction = action };
    }

    private PlanCandidate[] InternationalCandidates(string query, HashSet<string> terms)
    {
        var identifier = CitationRequest.EurLexIdentifier(query);
        if (EurLexClient.IsEurLexId(identifier))
        {
            var candidate = Candidate(CitationRequest.EurLex, null, nextTool: InstitutionRequest.EuTool);
            return [WithInstitutionAction(candidate, CitationRequest.EurLex, identifier, InstitutionRequest.EuTool)];
        }
        if (terms.Overlaps(["celex", "eur"]))
            return [Candidate(CitationRequest.EurLex, null, requiredInput: "CELEX veya ELI kimliği", nextTool: InstitutionRequest.EuTool)];
        if (UnTreatyQuery(query) is { } locator)
            return [Candidate(TreatyStatusSearchClient.UnSource, locator, IdentifierMode, nextTool: PublicCatalogServer.SearchTool)];
        if (terms.Contains("bm") && terms.Overlaps(["antlasma", "antlasmasi"]))
            return [Candidate(TreatyStatusSearchClient.UnSource, null, IdentifierMode, "BM antlaşma bölüm numarası ve taraf ülke (örnek: IV-11 | TUR)",
                PublicCatalogServer.SearchTool)];
        if (terms.Contains("antlasma"))
            return [Candidate("mfa-treaties", query)];
        var upper = query.ToUpperInvariant();
        var hudoc = Candidate("hudoc", null, requiredInput: "AİHM başvuru numarası ve dil (örnek: 1234/24 ENG)",
            nextTool: InstitutionRequest.CourtTool);
        var curia = Candidate(CitationRequest.InfoCuria, null, requiredInput: "ABAD dava numarası veya ECLI",
            nextTool: InstitutionRequest.CourtTool);
        if (InfoCuriaClient.IsInfoCuriaId(upper))
            return [WithInstitutionAction(curia, CitationRequest.InfoCuria, upper, InstitutionRequest.CourtTool)];
        if (HudocMetadataClient.IsHudocMetadataId(upper))
            return [WithInstitutionAction(hudoc, "hudoc-metadata", upper, InstitutionRequest.CourtTool)];
        if (terms.Overlaps(["aihm", "hudoc"]))
            return [hudoc];
        if (terms.Contains("abad"))
            return [curia];
        return [hudoc, curia];
    }

    private static PlanCandidate WithInstitutionAction(PlanCandidate candidate, string source, string identifier, string tool)
    {
        var action = ResearchToolHandoff.ForOfficial(tool, source, identifier, InstitutionResearchHandoffs.MetadataCoverage);
        return action is null ? candidate : candidate with { RequiredInput = null, NextArguments = action.Arguments, NextAction = action };
    }

    private static string? UnTreatyQuery(string query)
    {
        var candidate = StripPublisher(StripPublisher(StripPublisher(query, "BM Antlaşması"), "BM Antlaşma"), "BM");
        return candidate.Split('|', StringSplitOptions.TrimEntries) is [var identity, var country] &&
            UnTreatyStatusRecords.Lookup(identity.ToUpperInvariant()) is { } instrument && country.Length > 0
            ? instrument.Identity + " | " + country
            : null;
    }

    private PlanCandidate Candidate(string id, string? query, string? mode = null, string? requiredInput = null,
        string? nextTool = null, SearchFilters? filters = null)
    {
        var source = sources[id];
        JsonElement? arguments = null;
        SearchRequest? request = null;
        if (query is not null && source.StandaloneAccess == ApprovedSearch)
        {
            try
            {
                var wire = SearchBatchInput.ToWire(new(id, query, 1, filters ?? new()));
                var parsed = SearchRequest.Parse(wire);
                request = parsed;
                arguments = wire;
            }
            catch (ResearchFailure)
            {
                requiredInput ??= id == LegislativeSources.History ? EffectiveDateDoesNotMatch : source.Filters;
            }
        }
        mode ??= source.StandaloneAccess switch
        {
            ApprovedSearch => SearchMode,
            "approved-identifier" => IdentifierMode,
            _ => BrowserMode
        };
        return new(id, source.Name, source.Url, source.Kind, mode, source.Filters, source.Access, requiredInput,
            nextTool ?? (arguments.HasValue ? PublicCatalogServer.SearchTool : null), arguments,
            Describe(source, mode, request));
    }

    private static ResearchFailure Invalid() =>
        new("invalid-parameters", ResearchMessages.Get(ResearchMessages.SourcePlanInvalid));

    private sealed record PlanCandidate(string Source, string Name, string SourceUrl, string DocumentKind, string Mode,
        string Filters, string Scope, string? RequiredInput, string? NextTool, JsonElement? NextArguments,
        SourcePlanningCapabilities Capabilities, string? ScopeWarning = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HistoricalCoverage? HistoricalWindow = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ResearchToolHandoff? NextAction = null);

    private sealed record HistoricalCoverage(string Article, string Paragraph, DateOnly From, DateOnly ReviewedThrough);

    [GeneratedRegex(@"[\p{L}\d]+")]
    private static partial Regex Words();

    [GeneratedRegex(@"\A[1-9][0-9]{2,5}\z")]
    private static partial Regex LawNumber();

    [GeneratedRegex(@"\Aikn(?:\s+|\s*:\s*)")]
    private static partial Regex TenderPrefix();

    [GeneratedRegex(@"\b[0-9]{4}-[0-9]{2}-[0-9]{2}\b")]
    private static partial Regex GazetteDate();

    [GeneratedRegex(@"\b2/[0-9]{1,8}\b")]
    private static partial Regex ParliamentDocket();

    [GeneratedRegex(@"\A(?:(?<law>[1-9][0-9]{0,5})\s+sayili\s+kanun(?:['’]?un)?|hmk)\s+(?:(?<kind>gecici|ek|mukerrer)\s+)?(?<article>[1-9][0-9]{0,4})\.?\s*madde(?:si(?:nin)?|nin)?(?:\s+(?<paragraph>[1-9][0-9]{0,3})\.?\s*fikra(?:si)?)?\??\z")]
    private static partial Regex TurkishStatuteLocator();

    [GeneratedRegex(@"\A(?:hmk\s+(?:m\.?\s*)?|(?<law>[1-9][0-9]{0,5})\s+madde\s+)(?<article>[1-9][0-9]{0,4})/(?<paragraph>[1-9][0-9]{0,3})\z")]
    private static partial Regex CompactParagraphLocator();
}
