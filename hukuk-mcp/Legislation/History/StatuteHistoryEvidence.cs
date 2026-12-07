using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class StatuteHistoryEvidence
{
    private static readonly Regex ArticleHeader = new(@"(?<!\p{L})MADDE\s+(?<number>\d+)\s*[-–—]",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(300));
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(300));

    internal static (string Passage, string Hash) ReadOriginal(byte[] bytes, HistorySelection selection, CancellationToken token)
    {
        var initial = Parse(bytes, token);
        VerifyEffective(selection.Original, initial.Text);
        if (selection.Chain)
            VerifyGazetteHeader(selection.Original, initial.Text);
        return (ExtractParagraph(initial.Text, selection.Provision), initial.Hash);
    }

    internal static (string Change, string Reconstructed, string Hash) ReadAmendment(
        byte[] bytes, Provision provision, string original, CancellationToken token)
    {
        var amendment = Parse(bytes, token);
        var changeSection = Section(amendment.Text, provision.Amendment.ChangeArticle!);
        VerifyEffective(provision.Amendment, amendment.Text);
        var markers = provision.Amendment.ChangeMarkers!;
        var changeText = ExtractChange(changeSection, markers);
        if (provision.Amendment.TransitionMarker is { } transition && !amendment.Text.Contains(transition, StringComparison.Ordinal))
            throw Unverified();
        var replacement = original.IndexOf(provision.Replace, StringComparison.Ordinal);
        if (replacement < 0 || replacement != original.LastIndexOf(provision.Replace, StringComparison.Ordinal))
            throw Unverified();
        var modified = original[..replacement] + provision.With + original[(replacement + provision.Replace.Length)..];
        return (changeText, modified, amendment.Hash);
    }

    private static string ExtractParagraph(string body, Provision provision)
    {
        var section = Section(body, provision.Article.AsSpan(provision.Article.LastIndexOf(' ') + 1).ToString());
        var start = section.IndexOf(provision.Start, StringComparison.Ordinal);
        var end = start >= 0 ? section.IndexOf(provision.End, start, StringComparison.Ordinal) : -1;
        return end >= 0 ? section[start..(end + provision.End.Length)] : throw Unverified();
    }

    private static string ExtractChange(string section, string[] markers)
    {
        if (markers.Length != 2)
            throw Unverified();
        var start = section.IndexOf(markers[0], StringComparison.Ordinal);
        var end = start >= 0 ? section.IndexOf(markers[1], start, StringComparison.Ordinal) : -1;
        var sentence = end >= 0 ? section.IndexOf('.', end + markers[1].Length) : -1;
        return sentence >= 0 && sentence - start < 500 ? section[start..(sentence + 1)] : throw Unverified();
    }

    private static void VerifyEffective(Enactment law, string text)
    {
        var accepted = law.AcceptedOn.ToString("d/M/yyyy", CultureInfo.InvariantCulture);
        var heading = text[..Math.Min(1800, text.Length)];
        var identity = @"Kanun No\.?\s*:?\s*" + Regex.Escape(law.Law) + @"\s+Kabul Tarihi\s*:\s*" +
            Regex.Escape(accepted) + @"\b";
        if (!Regex.IsMatch(heading, identity, RegexOptions.CultureInvariant) ||
            !Section(text, law.EffectiveArticle).Contains(law.EffectiveMarker, StringComparison.Ordinal))
            throw Unverified();
    }

    private static void VerifyGazetteHeader(Enactment law, string text)
    {
        var heading = text.AsSpan(0, Math.Min(1800, text.Length)).ToString();
        var publication = law.PublishedOn.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("tr-TR"));
        if (!heading.Contains(publication, StringComparison.Ordinal) ||
            !Regex.IsMatch(heading, @"Sayı\s*:\s*" + Regex.Escape(law.GazetteIssue) + @"\b", RegexOptions.CultureInvariant))
            throw Unverified();
    }

    private static string Section(string text, string number)
    {
        var matches = ArticleHeader.Matches(text);
        for (var index = 0; index < matches.Count; index++)
        {
            var match = matches[index];
            if (match.Groups["number"].Value == number)
                return text[(match.Index + match.Length)..(index + 1 == matches.Count ? text.Length : matches[index + 1].Index)];
        }
        throw Unverified();
    }

    private static (string Text, string Hash) Parse(byte[] bytes, CancellationToken token)
    {
        string text;
        try
        {
            text = DocumentText.Html(bytes, token);
        }
        catch (DecoderFallbackException)
        {
            const int TurkishWindowsEncoding = 1254;
            var encoding = CodePagesEncodingProvider.Instance.GetEncoding(TurkishWindowsEncoding)!;
            text = DocumentText.Html(Encoding.UTF8.GetBytes(encoding.GetString(bytes)), token);
        }
        return (Whitespace.Replace(text.Normalize(), " ").Trim(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    internal static ResearchFailure Unverified() => new("needs-review", ResearchMessages.Get(ResearchMessages.UnverifiedEvidence));
}
