using System.Globalization;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed record UyapStatuteTree(string Title, string? PublishedUpdate, IReadOnlyList<UyapArticleNode> Articles)
{
    private const int MaxNodes = 5_000;
    private const int MaxDepth = 32;

    internal static UyapStatuteTree Read(byte[] bytes, UyapStatuteRequest request, CancellationToken token)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes);
            var root = UyapStatuteClient.OpenData(json);
            var lawNumber = Field(root, "title");
            var title = Field(root, "description");
            if (lawNumber is null || title is null || root.GetProperty("parentMaddeId").GetString() != "-1")
                throw UyapStatuteClient.Changed();
            if (lawNumber != request.LawNumber || Field(root, "mevzuatId") != request.DocumentId)
                throw UyapStatuteClient.IdentityUnverified();

            var updateDate = UpdateDate(root);
            var index = new List<UyapArticleNode>();
            var rootId = RequiredId(root);
            var visited = new HashSet<string>(StringComparer.Ordinal) { rootId };
            Traverse(root, rootId, [], 0);
            if (index.Count == 0)
                throw UyapStatuteClient.Changed();
            return new(title, updateDate, index);

            void Traverse(JsonElement parent, string parentId, IReadOnlyList<string> sectionPath, int depth)
            {
                token.ThrowIfCancellationRequested();
                var children = parent.GetProperty("children");
                if (children.GetArrayLength() > MaxNodes || depth >= MaxDepth)
                    throw UyapStatuteClient.Changed();
                foreach (var child in children.EnumerateArray())
                {
                    token.ThrowIfCancellationRequested();
                    var id = RequiredId(child);
                    if (!visited.Add(id) || visited.Count > MaxNodes || Field(child, "parentMaddeId") != parentId ||
                        Field(child, "mevzuatId") != request.DocumentId)
                        throw UyapStatuteClient.Changed();

                    var number = Field(child, "maddeNo");
                    var label = Field(child, "maddeBaslik") ?? Field(child, "title");
                    var childPath = sectionPath;
                    var address = number is null ? null : UyapStatuteRequest.NormalizeAddress(number);
                    if (address is not null)
                    {
                        index.Add(new(id, address, label ?? address, string.Join(" / ", sectionPath), UpdateDate(child)));
                    }
                    else if ((Field(child, "description") ?? Field(child, "title") ?? label) is { } section)
                        childPath = sectionPath.Append(section).ToArray();
                    Traverse(child, id, childPath, depth + 1);
                }
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw UyapStatuteClient.Changed();
        }
    }

    private static string RequiredId(JsonElement row)
    {
        var id = Field(row, "maddeId");
        if (id is not { Length: <= 12 } || !id.All(char.IsAsciiDigit))
            throw UyapStatuteClient.Changed();
        return id;
    }

    internal static string? Field(JsonElement row, string property)
    {
        var value = row.TryGetProperty(property, out var field) && field.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? field.ToString().Trim() : "";
        return value is { Length: > 0 and <= 500 } && !value.Any(char.IsControl) ? value : null;
    }

    private static string? UpdateDate(JsonElement row) =>
        DateTimeOffset.TryParse(Field(row, "guncellemeTarihi"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
            out var date) && date.Year is >= 1900 and <= 2200 ? date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) : null;
}

internal sealed record UyapArticleNode(string Id, string Address, string Label, string SectionPath, string? PublishedUpdate);
