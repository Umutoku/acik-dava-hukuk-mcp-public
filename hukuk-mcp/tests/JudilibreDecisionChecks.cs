using System.Security.Cryptography;
using System.Text;
using AcikDava.HukukMcp;

internal static class JudilibreDecisionChecks
{
    private const string Id = "5fca7d162a251e6bf9c78514";
    private const string OtherId = "5fca7d182a251e6bf9c7852b";
    private const string Decision = """
        {"id":"5fca7d162a251e6bf9c78514","jurisdiction":"cc","number":"17-18.194",
         "numbers":["17-18.194","16-21.165"],"ecli":"ECLI:FR:CCASS:2018:C301117","decision_date":"2018-12-20",
         "text":"UNSELECTED_CASE_BODY","url":"https://example.invalid/private"}
        """;

    internal static void Run(string root)
    {
        Directory.CreateDirectory(root);
        var json = Path.Combine(root, "selected-decision.json");
        var args = new[] { JudilibreDecisionPreview.Command, "--approve-json", json, "--id", Id };
        Write(Decision);
        var item = JudilibreDecisionPreview.Preview(args);
        if (item is not { Id: Id, Docket: "17-18.194", Proof: "approved-local-judilibre-json", RecordShape: "decision" })
            throw new InvalidOperationException("Judilibre decision identity and result shape must be bound exactly.");
        if (item.Sha256 != Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(json))) ||
            item.SourceUrl != "https://www.courdecassation.fr/decision/" + Id ||
            item.DecisionDate != new DateOnly(2018, 12, 20) || !item.Dockets.SequenceEqual(["16-21.165", "17-18.194"]))
            throw new InvalidOperationException("Judilibre metadata, citation or SHA-256 changed.");

        using var output = new StringWriter();
        using var errors = new StringWriter();
        if (JudilibreDecisionPreview.Run(args, output, errors) != 0 ||
            output.ToString().Contains("UNSELECTED_CASE_BODY", StringComparison.Ordinal) ||
            output.ToString().Contains("example.invalid", StringComparison.Ordinal) ||
            output.ToString().Contains("selected-decision", StringComparison.Ordinal) || errors.ToString().Length != 0)
            throw new InvalidOperationException("Judilibre preview exposed a case body or local path.");

        var other = Decision.Replace(Id, OtherId, StringComparison.Ordinal);
        Write(Batch(other, Decision));
        if (JudilibreDecisionPreview.Preview(args) is not { Id: Id, RecordShape: "export-batch" })
            throw new InvalidOperationException("The approved export batch did not select the unique exact decision.");
        Write(Batch(Decision, Decision));
        Expect("judilibre-identity-unverified", () => JudilibreDecisionPreview.Preview(args));
        Write(Batch(other));
        Expect("judilibre-identity-unverified", () => JudilibreDecisionPreview.Preview(args));
        Write(Decision.Replace("2018:C301117", "2019:C301117", StringComparison.Ordinal));
        Expect("invalid-judilibre-json", () => JudilibreDecisionPreview.Preview(args));
        Write(Decision.Replace("\"jurisdiction\":\"cc\"", "\"jurisdiction\":\"cc\",\"jurisdiction\":\"cc\"", StringComparison.Ordinal));
        Expect("invalid-judilibre-json", () => JudilibreDecisionPreview.Preview(args));
        Write("{");
        Expect("invalid-judilibre-json", () => JudilibreDecisionPreview.Preview(args));
        Write(Decision.Replace("\"ECLI:FR:CCASS:2018:C301117\"", "null", StringComparison.Ordinal));
        if (JudilibreDecisionPreview.Preview(args).Ecli is not null)
            throw new InvalidOperationException("Judilibre preview invented an absent ECLI.");
        Expect("invalid-parameters", () => JudilibreDecisionPreview.Preview([.. args[..2], "unapproved.json", .. args[3..]]));
        if (Directory.GetFiles(root).Length != 1)
            throw new InvalidOperationException("Judilibre preview wrote an unasked output file.");
        Console.WriteLine("Judilibre local JSON OK · exact case and batch · chronology and SHA-256 · metadata only");

        void Write(string value) => File.WriteAllText(json, value, new UTF8Encoding(true));
    }

    private static string Batch(params string[] decisions) => $$"""
        {"batch_size":10,"total":{{decisions.Length}},"results":[{{string.Join(",", decisions)}}]}
        """;

    private static void Expect(string code, Action action)
    {
        try { action(); }
        catch (ResearchFailure error) when (error.Code == code) { return; }
        throw new InvalidOperationException($"Expected Judilibre failure {code}.");
    }
}
