namespace AcikDava.HukukMcp;

internal sealed record StatuteArticle(
    string Address, string Text, int StartPage, int EndPage, string TextSha256, string Boundary);
