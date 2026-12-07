using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AcikDava.HukukMcp;

internal static class LocalIndexChecks
{
    internal static async Task Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var publicManifest = Path.Combine(directory, "public.json");
        var privateManifest = Path.Combine(directory, "private.json");
        var publicGrant = Grant("public-statute", "kanun.md", "Kamu mevzuatı", "kira gecikmesi", "https://www.mevzuat.gov.tr/");
        var privateGrant = Grant("private-note", "not.txt", "Özel dosya", "kira gizlihatirlatma");
        var publicIndex = new LocalSearchIndex(publicManifest, LocalCorpus.Public);
        var privateIndex = new LocalSearchIndex(privateManifest, LocalCorpus.Private);
        Save(publicManifest, "public", publicGrant);
        Save(privateManifest, "private", privateGrant);

        var lease = new LocalSearchRequest("kira");
        var pub = await publicIndex.Search(lease, default);
        var pri = await privateIndex.Search(lease, default);
        if (pub is not { Scope: "public", Mode: "lexical", ModelEnabled: false } || pub.Hits.Single().Id != publicGrant.Id ||
            pub.Hits[0].SourceUrl != publicGrant.SourceUrl || pub.Hits[0].SourceLabel != publicGrant.SourceLabel ||
            pri is not { Scope: "private", ModelEnabled: false } || pri.Hits.Single().Id != privateGrant.Id ||
            pri.Hits[0].SourceLabel != privateGrant.SourceLabel || pri.Hits[0].SourceUrl is not null)
            throw new Exception("Indexes did not return separate models-off results with source evidence.");

        var lexicalTypo = await publicIndex.Search(new("gecikme"), default);
        var publicVector = await publicIndex.Search(new("gecikme", LocalSearchRequest.Vector), default);
        var privateVector = await privateIndex.Search(new("gizlihatirlatm", LocalSearchRequest.Vector), default);
        var labelMiss = await publicIndex.Search(lease with { SourceLabel = privateGrant.SourceLabel }, default);
        if (lexicalTypo.Hits.Length != 0 || publicVector.Hits.Single().Id != publicGrant.Id ||
            privateVector.Hits.Single().Id != privateGrant.Id || labelMiss.Hits.Length != 0 ||
            publicVector.ModelEnabled || privateVector.ModelEnabled || publicVector.VectorMethod is null)
            throw new Exception("Vector opt-in, source filters, or model-free execution failed.");
        await Reject(new LocalSearchIndex(privateManifest, LocalCorpus.Public));
        await Reject(new LocalSearchIndex(publicManifest, LocalCorpus.Private));

        Save(privateManifest, "private");
        var revoked = await privateIndex.Search(new("gizlihatirlatm", LocalSearchRequest.Vector), default);
        if (revoked.Hits.Length != 0 || (await privateIndex.Search(lease, default)).Hits.Length != 0 ||
            (await publicIndex.Search(lease, default)).Hits.Single().Id != publicGrant.Id)
            throw new Exception("Revocation retained an indexed private passage or affected the public corpus.");

        Save(privateManifest, "private", privateGrant);
        if ((await privateIndex.Search(lease, default)).Hits.Length != 1)
            throw new Exception("Reapproval did not rebuild the index.");
        var changed = Grant(privateGrant.Id, privateGrant.Path, privateGrant.SourceLabel, "kira yeniicerik");
        var stale = await privateIndex.Search(lease, default);
        if (stale.Hits.Length != 0 || stale.SkippedDocuments != 1)
            throw new Exception("A changed file used the old approval.");
        Save(privateManifest, "private", changed);
        if ((await privateIndex.Search(new("yeniicerik"), default)).Hits.Single().Sha256 != changed.Sha256 ||
            (await privateIndex.Search(new("gizlihatirlatma"), default)).Hits.Length != 0)
            throw new Exception("New hash did not reindex the changed file.");

        File.WriteAllText(privateManifest, "{");
        await Reject(privateIndex);
        Save(privateManifest, "private", changed with { Path = "../not.txt" });
        await Reject(privateIndex);
        File.Delete(privateManifest);
        await Reject(privateIndex);
        Console.WriteLine("Local index OK · public/private isolation · lexical and optional model-free vector · source labels · warm revocation · hash-bound reindex");

        LocalIndexGrant Grant(string id, string path, string label, string content, string? url = null)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            File.WriteAllBytes(Path.Combine(directory, path), bytes);
            return new(id, path, id, label, Convert.ToHexStringLower(SHA256.HashData(bytes)), url);
        }

        static void Save(string path, string scope, params LocalIndexGrant[] grants) =>
            File.WriteAllText(path, JsonSerializer.Serialize(new LocalIndexManifest(scope, grants), LocalSearchRequest.Wire));

        async Task Reject(LocalSearchIndex index)
        {
            try
            {
                await index.Search(lease, default);
            }
            catch (ResearchFailure error) when (error.Code == "local-approval-unavailable")
            {
                return;
            }
            throw new Exception("Invalid or cross-scope approval was accepted.");
        }
    }
}
