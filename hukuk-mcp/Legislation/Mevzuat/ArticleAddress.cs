namespace AcikDava.HukukMcp;

internal static class ArticleAddress
{
    internal static string Key(string kind, string number)
    {
        var prefix = kind.Length == 0 ? "" : char.ToLowerInvariant(kind[0]) switch
        {
            'e' => "ek ",
            'g' => "geçici ",
            'm' => "mükerrer ",
            _ => throw new InvalidOperationException()
        };

        return prefix + "madde " + number.ToUpperInvariant();
    }
}
