using System.Security.Cryptography;
using System.Text.Json;

namespace AcikDava.HukukMcp;

internal sealed class VaultEncryption(string password)
{
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 600_000;
    private static ReadOnlySpan<byte> Magic => "ADVAULT1"u8;

    internal byte[] Encrypt(VaultArchive archive)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(archive, LocalSearchRequest.Wire);
        var headerLength = Magic.Length + SaltSize + NonceSize;
        var output = new byte[headerLength + TagSize + plain.Length];
        Magic.CopyTo(output);
        var salt = output.AsSpan(Magic.Length, SaltSize);
        var nonce = output.AsSpan(Magic.Length + SaltSize, NonceSize);
        RandomNumberGenerator.Fill(salt);
        RandomNumberGenerator.Fill(nonce);
        byte[]? key = null;
        try
        {
            key = Derive(salt);
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plain, output.AsSpan(headerLength + TagSize), output.AsSpan(headerLength, TagSize),
                output.AsSpan(0, headerLength));
            return output;
        }
        finally
        {
            if (key is not null) CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    internal VaultArchive Decrypt(byte[] encrypted, bool quoteApprovalKey, out byte[]? signingKey)
    {
        signingKey = null;
        var headerLength = Magic.Length + SaltSize + NonceSize;
        if (encrypted.Length <= headerLength + TagSize || !encrypted.AsSpan().StartsWith(Magic))
            throw new CryptographicException();
        var plain = new byte[encrypted.Length - headerLength - TagSize];
        byte[]? key = null;
        try
        {
            key = Derive(encrypted.AsSpan(Magic.Length, SaltSize));
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(encrypted.AsSpan(Magic.Length + SaltSize, NonceSize), encrypted.AsSpan(headerLength + TagSize),
                encrypted.AsSpan(headerLength, TagSize), plain, encrypted.AsSpan(0, headerLength));
            var archive = JsonSerializer.Deserialize<VaultArchive>(plain, LocalSearchRequest.Wire);
            if (archive is not null && archive.Valid())
            {
                if (quoteApprovalKey)
                    signingKey = HMACSHA256.HashData(key, "AcikDava/QuoteApproval/v1"u8);
                return archive;
            }
            archive?.Dispose();
            throw new CryptographicException();
        }
        finally
        {
            if (key is not null) CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    private byte[] Derive(ReadOnlySpan<byte> salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
}
