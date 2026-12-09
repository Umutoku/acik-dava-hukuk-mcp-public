using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal sealed class ExactLocalPhrase
{
    private readonly string phrase;
    private readonly Regex? registration;

    internal ExactLocalPhrase(string query)
    {
        phrase = SearchText.FoldTurkish(query.Trim());
        if (ProcurementSearchClient.RegistrationNumber().IsMatch(phrase))
        {
            var parts = phrase.Split('/');
            registration = new Regex($@"(?:^|[^\p{{L}}\p{{Nd}}]){parts[0]}[ \t]*/[ \t]*{parts[1]}(?:$|[^\p{{L}}\p{{Nd}}])",
                RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
        }
    }

    internal bool Matches(string passage)
    {
        var folded = SearchText.FoldTurkish(passage);
        return registration?.IsMatch(folded) ?? folded.Contains(phrase, StringComparison.Ordinal);
    }
}
