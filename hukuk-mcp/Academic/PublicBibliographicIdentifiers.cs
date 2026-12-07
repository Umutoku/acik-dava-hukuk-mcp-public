using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static class PublicBibliographicIdentifiers
{
    public static bool IsArticleNumber(string value)=>Regex.IsMatch(value,@"\A[1-9][0-9]{0,9}\z");
    public static bool IsDoi(string value)=>Regex.IsMatch(value,@"\A10\.[0-9]{4,9}/[-._;()/:A-Za-z0-9]{1,125}\z",RegexOptions.IgnoreCase);
}
