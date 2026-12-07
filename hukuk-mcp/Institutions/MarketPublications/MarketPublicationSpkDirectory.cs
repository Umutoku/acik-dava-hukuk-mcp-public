using System.Globalization;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal static class MarketPublicationSpkDirectory
{
    private const string PrincipleSource = "IlkeKarari";

    internal static MarketSpkIndexRecord? Read(byte[] bytes, string expectedNumber)
    {
        try
        {
            using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 20 });
            var collection = json.RootElement;
            if (collection.ValueKind != JsonValueKind.Array || collection.GetArrayLength() > 300)
                throw MarketPublicationSearchClient.Changed();
            var selected = new List<MarketSpkIndexRecord>();
            foreach (var item in collection.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("contentSource", out var contentSource))
                    throw MarketPublicationSearchClient.Changed();
                if (contentSource.GetString() != PrincipleSource)
                    continue;

                var title = item.GetProperty("title").GetString();
                if (title is not { Length: > 0 and <= 1024 })
                    throw MarketPublicationSearchClient.Changed();
                var identity = MarketPublicationPdf.SpkTitle(title);
                if (identity?.Number == expectedNumber)
                    selected.Add(ReadIdentity(item, identity));
            }
            return selected.Count switch
            {
                0 => null,
                1 => selected[0],
                _ => throw MarketPublicationSearchClient.Unverified()
            };
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw MarketPublicationSearchClient.Changed();
        }
    }

    private static MarketSpkIndexRecord ReadIdentity(JsonElement item, MarketSpkIdentity identity)
    {
        var file = item.GetProperty("contentID").GetInt32().ToString(CultureInfo.InvariantCulture);
        var link = item.GetProperty("link").GetString();
        var board = item.GetProperty("kurulToplantiNo").GetString()?.Replace('-', '/');
        var publishedDate = item.GetProperty("kurulKararTarih").GetString() ?? "";
        if (!MarketPublicationQuery.IsPositiveNumber(file) || link != $"IlkeKarari/Dosya/{file}" ||
            identity.BoardNumber != board || !RegulatorPublicationMarkup.TryDay(publishedDate, out var day) ||
            identity.Date != day)
            throw MarketPublicationSearchClient.Unverified();

        var year = item.GetProperty("bultenYili");
        var number = item.GetProperty("bultenNo");
        var bulletin = year.ValueKind == JsonValueKind.Number && number.ValueKind == JsonValueKind.Number
            ? $"{year.GetInt32().ToString(CultureInfo.InvariantCulture)}/{number.GetInt32().ToString(CultureInfo.InvariantCulture)}"
            : "";
        return new(file, identity, bulletin);
    }
}

internal sealed record MarketSpkIndexRecord(string File, MarketSpkIdentity Identity, string Bulletin)
{
    internal bool Matches(MarketSpkProof proof) =>
        proof.Record.Number == Identity.Number && proof.Record.Date == Identity.Date &&
        proof.BoardNumber == Identity.BoardNumber && proof.Form == Identity.Form &&
        (Bulletin.Length == 0 || Bulletin == proof.BulletinNumber);
}
