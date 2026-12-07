using System.Security.Cryptography;
using AcikDava.HukukMcp;

internal static class QuoteExpiryChecks
{
    internal static void Run(string directory)
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "consent.json");
        var vaultId = new string('a', 32);
        var revision = new string('b', 64);
        var documentId = new string('c', 32);
        using var opened = new VaultOpen(new(vaultId, []), revision, RandomNumberGenerator.GetBytes(32));
        var source = new QuoteSource(documentId, "Sentetik", revision, revision, revision, 1, 1, null, "utf8-text", 0, 1, "x");
        var preview = new QuotePreview(vaultId, revision, "Sentetik alıcı", QuoteApproval.External, [source]);
        var clock = new ManualClock();
        var grant = QuoteApproval.Save(opened, preview, path, clock, () => { }, CancellationToken.None);
        var connection = new QuoteConnection(grant.ConnectionId, grant.Recipient, grant.Mode);
        clock.Now = grant.ExpiresAt.AddTicks(-1);
        QuoteApproval.VerifySignature(opened, QuoteApproval.ReadSigned(path, connection, clock, CancellationToken.None).Signed);
        clock.Now = grant.ExpiresAt;
        try
        {
            _ = QuoteApproval.ReadSigned(path, connection, clock, CancellationToken.None);
        }
        catch (ResearchFailure error) when (error.Code == "needs-review")
        {
            Console.WriteLine("Quote expiry OK · genuine signed grant rejected at exact deadline");
            return;
        }
        throw new Exception("An expired signed quote grant remained valid.");
    }
}
