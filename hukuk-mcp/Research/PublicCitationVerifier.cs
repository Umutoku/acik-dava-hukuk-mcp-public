using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed class PublicCitationVerifier(PublicSearch? search, PublicDecisionReader? decisions,
    InstitutionReader? institutions, TimeProvider clock)
{
    internal const string Verified = "verified";
    internal const string Unresolved = "unresolved";
    internal const string Conflict = "conflict";
    internal const string NeedsReview = "needs-review";
    private const string Metadata = "metadata";
    private const string HistoricalVersion = "historical-version";
    private const string AsOfField = "asOf";
    private const string PassageHash = "passageSha256";
    private const string Turkish = "TUR";

    internal async Task<object> Run(CitationRequest request, CancellationToken token)
    {
        var results = new List<CitationCheck>();
        var resolved = new Dictionary<CitationClaim, CitationCheck>();
        foreach (var claim in request.Claims)
        {
            token.ThrowIfCancellationRequested();
            // Repeated claims with different graph keys share the same verification result.
            var identity = claim with { Key = "" };
            if (resolved.TryGetValue(identity, out var existing))
            {
                results.Add(existing with { Claim = claim });
                continue;
            }
            CitationCheck result;
            try
            {
                result = await RequestBudget.RunAfterSpacing(() => claim.Kind switch
                {
                    CitationRequest.Decision => Decision(claim, token),
                    CitationRequest.Statute => Statute(claim, token),
                    _ => Institution(claim, token)
                }, clock, token);
            }
            catch (ResearchFailure error)
            {
                result = new(claim, Unresolved, null, [], null, error.Code, error.Message, error.RetryAt);
            }
            resolved.Add(identity, result);
            results.Add(result);
        }

        var graph = CitationGraph.Build(results, request.Links ?? []);
        return new { checks = results, graph, untrustedContent = true };
    }

    private async Task<CitationCheck> Decision(CitationClaim claim, CancellationToken token)
    {
        var source = await (decisions ?? throw Review()).ReadDocument(new(claim.Identifier, 0), token);
        var date = SearchSourceCards.TryDecisionDate(source.DecisionDate, out var parsed)
            ? parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : "";
        var evidence = new CitationEvidence(source.Source, source.Id, source.Url, source.Title, date,
            source.Sha256, source.State, Turkish, source.RetrievedAt.ToString("O"), source.Court, source.EsasNo,
            source.KararNo, DocumentVersion: source.Version, Body: source.Text);
        return Compare(claim, evidence,
            (nameof(claim.Court), CitationGraph.NormalizeCourt(claim.Court!), CitationGraph.NormalizeCourt(source.Court)),
            (nameof(claim.EsasNo), string.IsNullOrEmpty(claim.EsasNo) ? null : claim.EsasNo, source.EsasNo),
            (nameof(claim.KararNo), claim.KararNo, source.KararNo),
            (nameof(claim.Date), claim.Date, date));
    }

    private async Task<CitationCheck> Statute(CitationClaim claim, CancellationToken token)
    {
        var query = LawQuery.Parse(claim.Identifier);
        var historical = claim.AsOf is not null;
        var result = await (search ?? throw Review()).Run(new(
            historical ? LegislativeSources.History : LegislativeSources.Law,
            claim.Identifier, 1, new(EffectiveOn: claim.AsOf)), token);
        if (!MatchesStatute(result, query, claim.AsOf))
            throw NoEvidence();
        var source = result.Sources[0];
        var observedAsOf = source.Details?.GetValueOrDefault(AsOfField);
        var article = result.Article;
        return Compare(claim, new CitationEvidence(source.Source, query.Number!, source.Url, source.Title, source.DecisionDate,
            source.Sha256, historical ? HistoricalVersion : article is null ? Metadata : "article",
            Turkish, source.RetrievedAt.ToString("O"), Article: query.Article, AsOf: observedAsOf,
            PassageSha256: article?.TextSha256 ?? source.Details?.GetValueOrDefault(PassageHash), StartPage: article?.StartPage,
            EndPage: article?.EndPage, Details: source.Details, Stale: result.Stale, Body: article?.Text ?? source.Text));
    }

    internal static JsonElement? StatuteArguments(SearchRequest request, PublicSearchResult result)
    {
        if (request.Source is not (LegislativeSources.Law or LegislativeSources.History) ||
            request.Page != 1 || request.LegislationType != "kanun" || request.SearchIn != "title" ||
            result.Status != "ok" || result.Stale)
            return null;

        var query = LawQuery.Parse(request.Query);
        var asOf = request.Filters.EffectiveOn;
        if (query.Article is null || !MatchesStatute(result, query, asOf))
            return null;

        var source = result.Sources[0];
        if (!LocalEvidenceFile.IsLowerSha256(source.Sha256))
            return null;

        var claim = new Dictionary<string, string>
        {
            ["key"] = CitationRequest.Statute,
            ["kind"] = CitationRequest.Statute,
            ["identifier"] = request.Query,
            ["sha256"] = source.Sha256
        };
        if (asOf is not null)
            claim[AsOfField] = asOf;
        return JsonSerializer.SerializeToElement(new { claims = new[] { claim } });
    }

    private static bool MatchesStatute(PublicSearchResult result, LawQuery query, string? asOf)
    {
        if (result.Sources is not [{ } source] || source.EsasNo != query.Number)
            return false;
        if (query.Article is null)
            return true;
        return asOf is null
            ? result.Article?.Address == query.Article
            : source.Details?.GetValueOrDefault(AsOfField) == asOf && source.State == HistoricalVersion &&
              !string.IsNullOrWhiteSpace(source.Text);
    }

    private async Task<CitationCheck> Institution(CitationClaim claim, CancellationToken token)
    {
        var identifier = claim.Kind == CitationRequest.EurLex ? CitationRequest.EurLexIdentifier(claim.Identifier) : claim.Identifier;
        var result = await (institutions ?? throw Review()).Run(new(claim.Kind, identifier), token);
        var documents = new[] { result.Document }.Concat(result.RelatedDocuments ?? []).ToArray();
        if (claim.Kind == CitationRequest.InfoCuria)
            documents = InfoCuriaClient.VerifiableDocuments(identifier, documents).ToArray();
        var matches = documents
            .Where(item => (claim.Date is null || item.Date == claim.Date) && (claim.Language is null || item.Language == claim.Language))
            .ToArray();
        if (matches.Length > 1)
            throw new ResearchFailure("ambiguous", ResearchMessages.Get(ResearchMessages.CitationAmbiguous));
        if (matches.Length == 0 && documents.Length > 1)
            throw new ResearchFailure("no-matching-record", ResearchMessages.Get(ResearchMessages.CitationAmbiguous));
        var item = matches.Length == 1 ? matches[0] : documents[0];
        var celex = claim.Kind == CitationRequest.EurLex ? item.Number : item.Celex;
        return Compare(claim, new CitationEvidence(claim.Kind, item.Number, item.SourceUrl ?? result.Url, item.Title,
            item.Date, result.Sha256, item.Coverage, item.Language, result.RetrievedAt, Celex: celex, Eli: item.Eli,
            Ecli: item.Ecli, Kind: item.Kind, HashScope: "metadata-response", TranslationStatus: "unverified"),
            (nameof(claim.Date), claim.Date, item.Date));
    }

    internal static CitationCheck Compare(CitationClaim claim, CitationEvidence evidence,
        params (string Field, string? Expected, string? Actual)[] fields)
    {
        var conflicts = new List<string>();
        var missing = new List<string>();
        foreach (var (field, expected, actual) in fields.Append((nameof(claim.Language), claim.Language, evidence.Language))
                     .Append((nameof(claim.Sha256), claim.Sha256, evidence.Sha256)))
        {
            if (expected is null)
                continue;
            if (string.IsNullOrWhiteSpace(actual))
                missing.Add(FieldName(field));
            else if (!expected.Equals(actual, StringComparison.OrdinalIgnoreCase))
                conflicts.Add(FieldName(field));
        }
        string? passage = null;
        if (claim.Passage is not null)
        {
            passage = CitationGraph.FindPassage(evidence.Body, claim.Passage);
            if (passage is null)
            {
                if (evidence.Coverage is "text" or "article" && evidence.Body.Length > 0)
                    conflicts.Add(FieldName(nameof(claim.Passage)));
                else
                    missing.Add(FieldName(nameof(claim.Passage)));
            }
        }
        if (evidence.Stale)
            missing.Add("freshness");
        var status = conflicts.Count > 0 ? Conflict : missing.Count > 0 ? Unresolved : Verified;
        return new(claim, status, evidence, conflicts.Concat(missing).ToArray(), passage,
            conflicts.Count > 0 ? "conflicting-evidence" : missing.Count > 0 ? "incomplete-evidence" : null);
    }

    private static string FieldName(string field) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(field);
    private static ResearchFailure Review() => new(NeedsReview, ResearchMessages.Get(ResearchMessages.CitationApproval));
    private static ResearchFailure NoEvidence() => new("identity-unverified", ResearchMessages.Get(ResearchMessages.UnverifiedEvidence));
}

internal sealed record CitationEvidence(string Source, string Identifier, string Url, string Title, string Date,
    string Sha256, string Coverage, string Language, string RetrievedAt, string? Court = null, string? EsasNo = null,
    string? KararNo = null, string? Article = null, string? AsOf = null, string? Celex = null, string? Eli = null,
    string? Ecli = null, string? Kind = null, string HashScope = "source-document", string? TranslationStatus = null,
    int? DocumentVersion = null, string? PassageSha256 = null, int? StartPage = null, int? EndPage = null,
    IReadOnlyDictionary<string, string>? Details = null, bool Stale = false, [property: JsonIgnore] string Body = "");

internal sealed record CitationCheck(CitationClaim Claim, string Status, CitationEvidence? Evidence, string[] Fields,
    string? Passage, string? Code = null, string? Message = null, DateTimeOffset? RetryAt = null);
