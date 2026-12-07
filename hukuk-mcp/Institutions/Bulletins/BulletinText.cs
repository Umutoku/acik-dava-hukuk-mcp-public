using System.Globalization;
using System.Text.RegularExpressions;

namespace AcikDava.HukukMcp;

internal static partial class BulletinText
{
    internal static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    internal static string Normalize(string? text) => Whitespace().Replace(text ?? "", " ").Trim().Normalize();

    [GeneratedRegex(@"[\s\u200B]+")]
    private static partial Regex Whitespace();
}
