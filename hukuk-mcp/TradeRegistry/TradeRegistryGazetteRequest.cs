using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record TradeRegistryGazetteRequest(int IssueNumber, DateOnly PublicationDate, int PrintedPage, int NoticeNumber)
{
    internal bool IsValid => IssueNumber is > 0 and <= 999_999 &&
        PublicationDate.Year is >= 1957 and <= 2200 &&
        PrintedPage is > 0 and <= 99_999 && NoticeNumber is > 0 and <= 999_999_999;

    internal static TradeRegistryGazetteRequest Parse(ReadOnlyMemory<char> payload)
    {
        try
        {
            using var json = JsonDocument.Parse(payload);
            var request = json.RootElement.Deserialize<TradeRegistryGazetteRequest>(LocalSearchRequest.Wire);
            return request is { IsValid: true } ? request : throw Invalid();
        }
        catch (JsonException)
        {
            throw Invalid();
        }
    }

    internal static ResearchFailure Invalid() => new("invalid-parameters",
        ResearchMessages.Get(ResearchMessages.TradeRegistryQuery));
}
