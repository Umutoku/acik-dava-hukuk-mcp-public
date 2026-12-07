using System.Globalization;
using System.Text;

namespace AcikDava.HukukMcp;

internal static class SearchText
{
    internal static string FoldTurkish(string value)
    {
        var folded = new StringBuilder();
        foreach (var character in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                folded.Append(character == 'ı' ? 'i' : char.ToLowerInvariant(character));
        }
        return folded.ToString();
    }
}
