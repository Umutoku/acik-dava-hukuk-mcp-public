namespace AcikDava.HukukMcp;

internal static class BedestenSource
{
    internal const string Id = "bedesten";
    internal const string Origin = "https://" + OfficialBudgetHosts.Bedesten;
    internal const string DecisionPortal = "https://mevzuat.adalet.gov.tr/ictihat/";
    internal const string ApplicationName = "UyapMevzuat";
    internal const int PageSize = 5;

    private static readonly Dictionary<string, string> CourtTypes = new(StringComparer.Ordinal)
    {
        ["yargitay"] = "YARGITAYKARARI",
        ["danistay"] = "DANISTAYKARAR",
        ["istinaf"] = "ISTINAFHUKUK",
        ["yerel"] = "YERELHUKUK"
    };

    internal static bool Supports(string source) => source == Id || CourtTypes.ContainsKey(source);

    internal static string[] SelectCourtTypes(string source) =>
        source == Id ? CourtTypes.Values.ToArray() : [CourtTypes[source]];

    internal static string SourceFor(string? courtType) => CourtTypes.First(pair => pair.Value == courtType).Key;
}
