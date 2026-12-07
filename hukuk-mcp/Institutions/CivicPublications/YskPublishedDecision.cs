using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.CivicPublicationRecords;

namespace AcikDava.HukukMcp;

internal sealed partial record YskPublishedDecision(string Number, string DocumentId)
{
    internal const string SampleNumber = "2024/5";
    internal const string SampleDocumentId = "46637392";

    internal Uri Address => new($"{YskPortal}/doc/karar/dosya/{DocumentId}/{Number.Replace('/', '-')}.pdf");

    internal static YskPublishedDecision? Parse(string query)
    {
        if (query == SampleNumber)
            return new(SampleNumber, SampleDocumentId);
        var match = Locator().Match(query);
        return match.Success ? new(match.Groups["number"].Value, match.Groups["id"].Value) : null;
    }

    [GeneratedRegex(@"\A(?<number>[12][0-9]{3}/[1-9][0-9]{0,8}) *\| *belge:(?<id>[1-9][0-9]{2,8})\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Locator();
}
