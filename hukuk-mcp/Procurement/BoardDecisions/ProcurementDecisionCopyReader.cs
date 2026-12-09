using System.Text.RegularExpressions;
using static AcikDava.HukukMcp.InstitutionDocumentParsing;

namespace AcikDava.HukukMcp;

internal static partial class ProcurementDecisionCopyReader
{
    private const string IknDetail = "ikn";
    private const string ReportedOkasCode = "reportedOkasCode";
    private const string ReportedOkasDescription = "reportedOkasDescription";
    private const string DecisionKind = "procurement-board-decision";
    private const string PreviewCoverage = "preview";

    internal static OfficialPublicDocument Read(byte[] bytes, string address, CancellationToken token)
    {
        var text = DocumentText.Html(bytes, token);
        var heading = Heading().Match(text);
        if (!heading.Success)
            throw Unrecognized();

        var decision = Decision().Match(text, heading.Index + heading.Length);
        if (!decision.Success)
            throw Unrecognized();

        var introduction = Applicant().Match(text, heading.Index + heading.Length, decision.Index - heading.Index - heading.Length);
        var start = introduction.Success ? introduction.Index : decision.Index;
        var metadata = text.AsSpan(heading.Index + heading.Length, start - heading.Index - heading.Length).ToString();
        var number = Number().Match(metadata).Groups[1].Value;
        var date = DecisionDate().Match(metadata).Groups[1].Value;
        if (number.Length == 0 || date.Length == 0 || decision.Index + decision.Length == text.Length)
            throw Unrecognized();

        var registrations = TenderReference().Matches(text[start..decision.Index]).Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal).Take(2).ToArray();
        var ikn = registrations is [var registration] ? registration : "";
        var body = text[start..].Trim();
        var document = new OfficialPublicDocument(ResearchMessages.Get(ResearchMessages.ProcurementDecisionTitle),
            DecisionKind, number, Date(date, ["d.M.yyyy"]), "TUR", PreviewCoverage, Preview(body), address);
        var details = new Dictionary<string, string>();
        if (ikn.Length != 0)
            details[IknDetail] = ikn;
        var reportedSelections = ContractingAuthorityOkas().Matches(text[decision.Index..])
            .Select(match => (Code: match.Groups["code"].Value, Description: match.Groups["label"].Value.Trim()))
            .Distinct().Take(2).ToArray();
        if (reportedSelections is [var selection] && selection.Description.Length != 0)
        {
            details[ReportedOkasCode] = selection.Code;
            details[ReportedOkasDescription] = selection.Description;
        }
        return details.Count == 0 ? document : document with { Details = details, NextAction = ProcurementHandoffs.Tender(ikn) };
    }

    [GeneratedRegex(@"KAMU\s+İHALE\s+KURULU\s+KARARI", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Heading();

    [GeneratedRegex(@"Karar\s+No\s*:\s*(20[0-9]{2}/[A-Z]{2}(?:\.[A-Z]{1,4})?-[1-9][0-9]{0,6})(?![0-9])", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Number();

    [GeneratedRegex(@"Karar\s+Tarihi\s*:\s*([0-9]{1,2}\.[0-9]{1,2}\.[0-9]{4})(?![0-9])", RegexOptions.CultureInvariant, 100)]
    private static partial Regex DecisionDate();

    [GeneratedRegex(@"BAŞVURU\s+SAHİBİ\s*:", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Applicant();

    [GeneratedRegex(@"(?<!\p{L})KARAR\s*:\s*", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Decision();

    [GeneratedRegex(@"BAŞVURUYA\s+KONU\s+İHALE\s*:\s*(20[0-9]{2}/[1-9][0-9]{0,8})(?![0-9])", RegexOptions.CultureInvariant, 100)]
    private static partial Regex TenderReference();

    [GeneratedRegex("[İi]dare\\s+tarafından\\s+OKAS\\s+kodunun\\s+(?<code>[0-9]{8,9})\\s+ve\\s+OKAS\\s+açıklamasının\\s+[“\"](?<label>[\\p{L}\\p{M}0-9 ,;.:()/+&'’–-]{1,200})[”\"]", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ContractingAuthorityOkas();
}
