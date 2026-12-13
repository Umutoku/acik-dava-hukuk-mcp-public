using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AcikDava.HukukMcp;

internal sealed record DecisionCitationHandoff(JsonElement? Arguments, string? Issue)
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    internal static DecisionCitationHandoff Build(SearchDocument document)
    {
        if (document.State != "text")
            return new(null, ResearchMessages.DecisionTextPartial);
        if (!SearchSourceCards.TryDecisionDate(document.DecisionDate, out var date))
            return new(null, ResearchMessages.DecisionDateInvalid);

        var claim = new CitationClaim(CitationRequest.Decision, CitationRequest.Decision, document.Id,
            document.Court, document.Source == CourtDecisionSources.AymIndividual ? null : document.EsasNo,
            document.KararNo, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Sha256: document.Sha256);
        if (!LocalEvidenceFile.IsLowerSha256(document.Sha256) || !CitationRequest.Valid(claim))
            return new(null, ResearchMessages.DecisionCitationMissing);

        return new(JsonSerializer.SerializeToElement(new CitationRequest([claim]), Wire), null);
    }
}
