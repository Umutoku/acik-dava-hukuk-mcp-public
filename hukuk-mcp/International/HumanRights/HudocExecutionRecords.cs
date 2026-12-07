using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class HudocExecutionRecords
{
    private const string ResultsPath = "/app/query/results";
    private const string RecordPath = "/eng";
    private const string Execution = "CEC";
    private const string CommitteeDecision = "CMDEC";
    private const string English = "ENG";
    private const string ApplicationField = "execappno";
    private const string IdentifierField = "execidentifier";
    private const string DateField = "execpublisheddate";
    private const string DisplayDateField = "execpublisheddateastext";
    private const string DocumentTypeField = "execdocumenttype";
    private const string LanguageField = "execlanguage";
    private const string StateField = "execstate";
    private const string ReferenceField = "execdocumentreference";
    private const string CaseFields = IdentifierField + ",exectitle," + ApplicationField + "," + DocumentTypeField +
        "," + StateField + ",execisclosed,execsupervision,execjudgmentdateastext,execfinaljudgmentdateastext," + LanguageField;
    private const string CommitteeFields = IdentifierField + "," + ApplicationField + "," + DocumentTypeField +
        "," + StateField + "," + ReferenceField + "," + DateField + "," + DisplayDateField + "," + LanguageField;
    private static readonly Uri Origin = new($"https://{OfficialBudgetHosts.HudocExecution}");

    internal static bool IsApplicationNumber(string value) => ApplicationNumber().IsMatch(value);

    internal static Uri CaseSearch(string application) =>
        Search(Execution, ApplicationField, application, CaseFields);

    internal static Uri CommitteeSearch(string application) =>
        Search(CommitteeDecision, ApplicationField, application, CommitteeFields, DateField + " Descending");

    internal static Uri CommitteeItem(string id) =>
        Search(CommitteeDecision, IdentifierField, id, CommitteeFields);

    internal static Uri RecordAddress(string id) => new(Origin, $"{RecordPath}?i={Uri.EscapeDataString(id)}");

    private static Uri Search(string type, string field, string value, string select, string sort = "")
    {
        var query = $"(contentsitename:EXEC) AND ({DocumentTypeField}:{type}) AND ({LanguageField}:{English}) AND {field}=\"{value}\"";
        return new Uri(Origin, $"{ResultsPath}?query={Uri.EscapeDataString(query)}&select={select}&sort={Uri.EscapeDataString(sort)}&start=0&length=1");
    }

    internal static ExecutionRecord? Case(byte[] bytes, string application)
    {
        var row = First(bytes, allowMore: false);
        if (row is not { } columns)
            return null;
        var id = Required(columns, IdentifierField);
        var state = Required(columns, StateField);
        var title = Required(columns, "exectitle");
        if (!CaseIdentifier().IsMatch(id) || !StateCode().IsMatch(state) || !Matches(columns, Execution, application, state) ||
            title.Length > 512 || DisplayDate(Required(columns, "execjudgmentdateastext")) is not { } judgment)
            throw Changed();

        var status = Required(columns, "execisclosed") switch
        {
            "True" => "closed",
            "False" => "pending",
            _ => throw Changed()
        };
        var supervision = Field(columns, "execsupervision") switch
        {
            "ENHA" => "enhanced",
            "STAND" => "standard",
            _ => null
        };
        var final = Field(columns, "execfinaljudgmentdateastext");
        return new(id, title, state, status, supervision, judgment,
            string.IsNullOrEmpty(final) ? null : DisplayDate(final) ?? throw Changed());
    }

    internal static CommitteeRecord? Committee(byte[] bytes, string application, string state, string? expectedId = null)
    {
        var row = First(bytes, allowMore: expectedId is null);
        if (row is not { } columns)
            return null;
        var id = Required(columns, IdentifierField);
        var reference = Required(columns, ReferenceField);
        if (!Matches(columns, CommitteeDecision, application, state) || !CommitteeReference().IsMatch(reference) ||
            id != reference + "E" || (expectedId is not null && id != expectedId) ||
            DisplayDate(Required(columns, DisplayDateField)) is not { } date ||
            !DateTime.TryParseExact(Required(columns, DateField), "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var indexed) || date != Iso(DateOnly.FromDateTime(indexed)))
            throw Changed();
        return new(id, reference, date);
    }

    private static bool Matches(JsonElement columns, string type, string application, string state) =>
        Required(columns, DocumentTypeField) == type && Required(columns, LanguageField) == English &&
        Required(columns, StateField) == state &&
        Required(columns, ApplicationField).Split(';', StringSplitOptions.TrimEntries).Contains(application, StringComparer.Ordinal);

    private static JsonElement? First(byte[] bytes, bool allowMore)
    {
        try
        {
            using var response = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 12 });
            var root = response.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("resultcount", out var count) || count.ValueKind != JsonValueKind.Number ||
                !count.TryGetInt32(out var total) || total < 0 || (!allowMore && total > 1) ||
                !root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array ||
                results.GetArrayLength() != Math.Min(total, 1) ||
                (root.TryGetProperty("message", out var message) && message.ValueKind != JsonValueKind.Null))
                throw Changed();
            if (total == 0)
                return null;
            if (results[0].ValueKind != JsonValueKind.Object ||
                !results[0].TryGetProperty("columns", out var columns) || columns.ValueKind != JsonValueKind.Object)
                throw Changed();
            return columns.Clone();
        }
        catch (JsonException)
        {
            throw Changed();
        }
    }

    private static string? Field(JsonElement row, string key)
    {
        if (!row.TryGetProperty(key, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : throw Changed();
    }

    private static string Required(JsonElement row, string key) =>
        Field(row, key) is { Length: > 0 } value ? value : throw Changed();

    private static string? DisplayDate(string value) =>
        DateTime.TryParseExact(value, ["d/M/yyyy", "d/M/yyyy HH:mm:ss"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? Iso(DateOnly.FromDateTime(date)) : null;

    private static string Iso(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static ResearchFailure Changed() => new("source-changed", ResearchMessages.Get(ResearchMessages.HudocExecutionResponse));

    internal sealed record ExecutionRecord(string Id, string Title, string State, string Status, string? Supervision,
        string JudgmentDate, string? FinalJudgmentDate);
    internal sealed record CommitteeRecord(string Id, string Reference, string Date);

    [GeneratedRegex(@"\A[1-9][0-9]{0,6}/[0-9]{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ApplicationNumber();
    [GeneratedRegex(@"\A004-[0-9]{1,10}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CaseIdentifier();
    [GeneratedRegex(@"\A[A-Z]{3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex StateCode();
    [GeneratedRegex(@"\ACM/Del/Dec\([0-9]{4}\)[0-9]{3,5}/[A-Za-z0-9.-]{1,36}\z", RegexOptions.CultureInvariant)]
    private static partial Regex CommitteeReference();
}
