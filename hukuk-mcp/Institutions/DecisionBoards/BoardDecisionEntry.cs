namespace AcikDava.HukukMcp;

internal sealed record BoardDecisionEntry(Uri Document, string Key, string Title, string Number = "",
    string Date = "", string Meeting = "", string ArchiveLabel = "", string ArchiveCategory = "", string Keywords = "");

internal sealed record BoardDecisionIndex(IReadOnlyList<BoardDecisionEntry> Entries, bool HasMore = false,
    bool Incomplete = false);
