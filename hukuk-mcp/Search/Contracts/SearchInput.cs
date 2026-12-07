namespace AcikDava.HukukMcp;

internal sealed record SearchInput(string? Source, string? Query, int? Page, SearchFilters? Filters);
