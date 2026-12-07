using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace AcikDava.HukukMcp;

internal static partial class IloCeacrPdfPreview
{
    internal const string Command = "ilo-ceacr-pdf-preview";
    private const string ApprovePdf = "--approve-pdf";
    private const string ConventionOption = "--convention";
    private const string Country = "Türkiye";
    private const string Publisher = "International Labour Organization";
    private const string ReportIdentifier = "ILC.114/III(A)";
    private const string ReportTitle = "Application of International Labour Standards 2026";
    private const string WebIsbn = "978-92-2-042502-2";
    private const string Licence = "CC BY 4.0";
    private const string ArchiveSha256 = "7440fc2f1a9f0499b0bd4390b3fa11fba635f176930535537916819479f33f35";
    internal const string PublicationUrl = "https://www.ilo.org/resource/conference-paper/ilc/ilc114/application-international-labour-standards-2026";
    private const string OfficialPdf = "https://www.ilo.org/sites/default/files/2026-02/Report%20III%28A%29-2026-%5BNORMES-251223-001%5D-Web-EN.pdf";
    private const int MaximumPdfBytes = 40 * 1024 * 1024;
    private const int ReportPages = 1125;
    private const int CountryIndexPage = 26;
    private const int ConferenceYear = 2026;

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

    private static IloCeacrObservation Preview(string[] args)
    {
        if (args is not [Command, ApprovePdf, var path, ConventionOption, var convention] ||
            !LocalEvidenceFile.IsLocalPath(path) || OperatingSystem.IsWindows() && path.AsSpan(3).Contains(':') ||
            !Path.GetExtension(path).Equals(LocalDocumentText.PdfExtension, StringComparison.OrdinalIgnoreCase) ||
            !ConventionCode().IsMatch(convention))
            throw new ResearchFailure("invalid-parameters", ResearchMessages.Get(ResearchMessages.IloCeacrPdfArguments));

        try
        {
            var bytes = LocalEvidenceFile.ReadFile(Path.GetFullPath(path), MaximumPdfBytes, CancellationToken.None);
            var sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (sha256 != ArchiveSha256)
                throw Unverified();
            return ReadVerifiedReport(bytes, convention.ToUpperInvariant(), sha256);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw LocalEvidenceFile.Unavailable();
        }
    }

    private static IloCeacrObservation ReadVerifiedReport(byte[] bytes, string convention, string sha256)
    {
        try
        {
            using var pdf = PdfDocument.Open(bytes);
            if (pdf.NumberOfPages != ReportPages ||
                !ReadPage(pdf, 2).Contains(ReportIdentifier, StringComparison.Ordinal))
                throw Unverified();
            var rights = ReadPage(pdf, 3);
            if (!rights.Contains(Licence, StringComparison.Ordinal) || !rights.Contains(WebIsbn, StringComparison.Ordinal))
                throw Unverified();

            var index = ReadPage(pdf, CountryIndexPage);
            var printedPage = FindCountryIndexPage(index, convention);
            var startPage = PhysicalObservationPage(convention);
            var page = ReadPage(pdf, startPage);
            if (!HasObservationHeading(page, convention, printedPage))
                throw Unverified();

            var source = OfficialPdf + "#page=" + startPage.ToString(CultureInfo.InvariantCulture);
            return new("approved-local-ilo-ceacr-observation-index", Publisher, ConferenceYear, ReportIdentifier,
                ReportTitle, Country, convention, "annual-report-observation", CountryIndexPage, printedPage, startPage,
                PublicationUrl, source, Licence, sha256);
        }
        catch (Exception error) when (error is not (ResearchFailure or OutOfMemoryException))
        {
            throw Unverified();
        }
    }

    internal static int FindCountryIndexPage(string index, string convention)
    {
        var lines = Lines(index);
        if (!lines.Any(line => line.Equals("Index of comments by country", StringComparison.Ordinal)) ||
            lines.Count(line => line == Country) != 1)
            throw Unverified();

        var entry = lines.Skip(Array.IndexOf(lines, Country) + 1).Select(line => IndexRow().Match(line))
            .TakeWhile(match => match.Success).Where(match => match.Groups["code"].Value == convention).Take(2).ToArray();
        if (entry.Length == 0)
            throw new ResearchFailure("ilo-ceacr-observation-not-indexed", ResearchMessages.Get(ResearchMessages.IloCeacrObservationMissing));
        if (entry is not [var match] || !int.TryParse(match.Groups["page"].Value, CultureInfo.InvariantCulture, out var page))
            throw Unverified();
        return page;
    }

    private static int PhysicalObservationPage(string convention) => convention switch
    {
        "C087" => 287,
        "C098" => 294,
        "C100" or "C111" => 765,
        "C135" or "C151" => 299,
        _ => throw Unverified()
    };

    private static bool HasObservationHeading(string page, string convention, int printedPage)
    {
        var lines = Lines(page);
        var pageNumber = printedPage.ToString(CultureInfo.InvariantCulture);
        var headerMatches = lines.Take(6).Any(line => line.StartsWith(pageNumber + " ", StringComparison.Ordinal) ||
            line.EndsWith(" " + pageNumber, StringComparison.Ordinal));
        var heading = convention switch
        {
            "C087" => "Freedom of Association and Protection of the Right to Organise Convention, 1948 (No. 87)",
            "C098" => "Right to Organise and Collective Bargaining Convention, 1949 (No. 98)",
            "C100" => "Equal Remuneration Convention, 1951 (No. 100)",
            "C111" => "Discrimination (Employment and Occupation) Convention, 1958 (No. 111)",
            "C135" => "Workers’ Representatives Convention, 1971 (No. 135)",
            "C151" => "Labour Relations (Public Service) Convention, 1978 (No. 151)",
            _ => throw Unverified()
        };
        return headerMatches && RegulatorPublicationMarkup.Compact(page).Contains(heading, StringComparison.Ordinal);
    }

    private static string ReadPage(PdfDocument pdf, int page) => ContentOrderTextExtractor.GetText(pdf.GetPage(page));

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static ResearchFailure Unverified() =>
        new("ilo-ceacr-identity-unverified", ResearchMessages.Get(ResearchMessages.IloCeacrPdfUnverified));

    [GeneratedRegex(@"\AC[0-9]{3}\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex ConventionCode();

    [GeneratedRegex(@"\A(?<code>C[0-9]{3})\s+\.+\s+(?<page>[1-9][0-9]{0,3})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex IndexRow();
}

internal sealed record IloCeacrObservation(string Proof, string Publisher, int ConferenceYear, string ReportIdentifier,
    string ReportTitle, string Country, string Convention, string Scope, int CountryIndexPdfPage, int PrintedPage,
    int PdfPage, string PublisherUrl, string DocumentUrl, string Licence, string Sha256);
