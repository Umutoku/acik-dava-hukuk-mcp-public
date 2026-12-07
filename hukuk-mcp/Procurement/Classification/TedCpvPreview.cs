using System.Security.Cryptography;
using System.Text.Json;
using AngleSharp.Dom;

namespace AcikDava.HukukMcp;

internal static class TedCpvPreview
{
    internal const string Command = "ted-cpv-preview";
    internal const string SourceUrl = "https://docs.ted.europa.eu/eforms/latest/reference/code-lists/cpv.html";
    private const string Dataset = "http://publications.europa.eu/resource/dataset/cpv";
    private const string Regulation = "https://eur-lex.europa.eu/eli/reg/2008/213/oj";
    private const string ApproveHtml = "--approve-html";
    private const string Code = "--code";
    private const string Version = "2008";
    private const int MaxBytes = 4 * 1024 * 1024;

    internal static int Run(string[] args, TextWriter output, TextWriter errors)
    {
        try
        {
            output.WriteLine(JsonSerializer.Serialize(Preview(args), LocalSearchRequest.Wire));
            return 0;
        }
        catch (ResearchFailure failure)
        {
            errors.WriteLine(JsonSerializer.Serialize(new { failure.Code, failure.Message }, LocalSearchRequest.Wire));
            return 2;
        }
    }

    internal static TedCpvResult Preview(string[] args)
    {
        if (args is not [Command, ApproveHtml, var path, Code, var code] ||
            !LocalEvidenceFile.IsLocalPath(path) || !Path.GetExtension(path).Equals(".html", StringComparison.OrdinalIgnoreCase) ||
            OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') || !IsCode(code))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.TedCpvArguments));

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(path, MaxBytes, CancellationToken.None);
            return Parse(bytes, code);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    internal static TedCpvResult Parse(byte[] bytes, string code)
    {
        using var document = RegulatorPublicationMarkup.Parse(bytes);
        if (document.QuerySelector("link[rel=canonical]")?.GetAttribute("href") != SourceUrl ||
            document.QuerySelector("article.doc h1.page code")?.TextContent != "cpv" ||
            document.QuerySelector("#preamble a[href='" + Dataset + "']") is null ||
            document.QuerySelectorAll("#preamble tr").Count(row => Pair(row, "Version") == Version) != 1 ||
            document.QuerySelector("article.doc #_codes")?.ParentElement?.QuerySelector("table") is not { } table)
            throw Unverified();

        var entries = table.QuerySelectorAll("tr").Select(row => Pair(row, code)).OfType<string>().Take(2).ToArray();
        if (entries.Length == 0)
            throw new ResearchFailure("cpv-not-found", ResearchMessages.Get(ResearchMessages.TedCpvNotFound));
        if (entries is not [var label] || label.Length is < 1 or > 360)
            throw Unverified();

        return new("approved-local-ted-cpv-codelist", code, label, Version, "en", SourceUrl, Regulation,
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private static string? Pair(IElement row, string key) =>
        row.Children is [var left, var right] && left.ClassList.Contains("hdlist1") && right.ClassList.Contains("hdlist2") &&
        RegulatorPublicationMarkup.Compact(left.TextContent) == key
            ? RegulatorPublicationMarkup.Compact(right.TextContent)
            : null;

    private static bool IsCode(string value) => value.Length == 8 && value.All(char.IsAsciiDigit);

    private static ResearchFailure Unverified() => new("cpv-codelist-unverified", ResearchMessages.Get(ResearchMessages.TedCpvIdentity));
}

internal sealed record TedCpvResult(string Proof, string Code, string Description, string Version, string Language,
    string SourceUrl, string RegulationUrl, string Sha256);
