using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class GibTaxPublishedText
{
    private const int MaximumPreview = 8000;
    private const int PublishedStatus = 2;
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(200);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant, MatchTimeout);
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static GibTaxEvidence Read(GibTaxPublication item, byte[] payload, CancellationToken token)
    {
        try
        {
            var evidence = item.Kind == GibTaxCatalogue.Legislation
                ? new GibTaxEvidence(item.Title, ReadLaw(item, payload, token))
                : ReadGib(item, payload, token);
            var text = evidence.Preview;
            var end = Math.Min(text.Length, MaximumPreview);
            if (end < text.Length && char.IsLowSurrogate(text[end]))
                end--;
            return evidence with { Preview = text[..end] };
        }
        catch (Exception error) when (error is not (OperationCanceledException or ResearchFailure or OutOfMemoryException))
        {
            throw GibTaxSearchClient.Changed();
        }
    }

    private static string ReadLaw(GibTaxPublication item, byte[] payload, CancellationToken token)
    {
        var cover = "";
        var (text, _) = DocumentText.Pdf(payload, token, observePage: (page, content) =>
        {
            if (page == 1)
                cover = Fold(content);
        });
        if (!cover.Contains(Fold(item.LawTitle), StringComparison.Ordinal) ||
            !Match(cover, @"\bkanun\s+(?:numarasi|no)\b\s*[:.]?\s*" + NumberPattern(item.LawNumber)).Success ||
            !Match(cover, @"\byayimlandigi.{0,120}" + DatePattern(item.PublishedOn) +
                @"\s+sayi\s*:\s*" + NumberPattern(item.GazetteNumber!)).Success)
            throw GibTaxSearchClient.Changed();
        return text;
    }

    private static GibTaxEvidence ReadGib(GibTaxPublication item, byte[] payload, CancellationToken token)
    {
        using var json = JsonDocument.Parse(payload);
        var result = json.RootElement;
        if (result.GetProperty("status").GetInt32() != 200)
            throw GibTaxSearchClient.Changed();
        var row = result.GetProperty("resultContainer");
        if (row.GetProperty("id").GetInt32() != item.AgencyId ||
            row.GetProperty("status").GetInt32() != PublishedStatus ||
            row.GetProperty("deleted").GetBoolean() ||
            row.GetProperty("siteLink").GetString() != item.Address ||
            row.GetProperty("kanunNo").GetString() != item.LawNumber ||
            row.GetProperty(item.Kind + "No").GetString() != item.Number ||
            !DateTime.TryParseExact(row.GetProperty(item.Kind + "Tarih").GetString(),
                "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var published) ||
            DateOnly.FromDateTime(published) != item.PublishedOn)
            throw GibTaxSearchClient.Changed();

        var lawTitle = row.GetProperty("kanunTitle").GetString()?.Trim() ?? "";
        if (Fold(lawTitle.TrimEnd().Replace("(*)", "", StringComparison.Ordinal)) != Fold(item.LawTitle))
            throw GibTaxSearchClient.Changed();

        var description = row.GetProperty("description").GetString();
        var title = row.GetProperty("title").GetString()?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(description) || title.Length is < 1 or > 512 || title.Any(char.IsControl))
            throw GibTaxSearchClient.Changed();
        var body = DocumentText.Html(Utf8.GetBytes(description), token);
        if (body.Length < 200 || !Fold(body).Contains("gelir idaresi", StringComparison.Ordinal))
            throw GibTaxSearchClient.Changed();
        return new(title, body);
    }

    private static string Fold(string value) => Spaces.Replace(SearchText.FoldTurkish(value), " ").Trim();

    private static string NumberPattern(string value) => Regex.Escape(value) + @"(?=\s|$)";

    private static string DatePattern(DateOnly date) => FormattableString.Invariant(
        $@"0?{date.Day}\s*[./]\s*0?{date.Month}\s*[./]\s*{date.Year}(?=\s|$)");

    private static Match Match(string input, string pattern) =>
        Regex.Match(input, pattern, RegexOptions.CultureInvariant, MatchTimeout);
}

internal sealed record GibTaxEvidence(string Title, string Preview);
