using System.Security.Cryptography;
using System.Text;

namespace SmartX.Api.Services;

public sealed class FileEncryptionService
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("SMXENC01");
    private readonly byte[] _encryptionKey;
    private readonly byte[] _authenticationKey;

    public FileEncryptionService(FileKeyProvider keys)
    {
        _encryptionKey = keys.MasterKey[..32];
        _authenticationKey = keys.MasterKey[32..64];
    }

    public async Task EncryptToFileAsync(Stream input, string destinationPath, CancellationToken cancellationToken)
    {
        var iv = RandomNumberGenerator.GetBytes(16);
        await using (var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await output.WriteAsync(Magic, cancellationToken);
            await output.WriteAsync(iv, cancellationToken);

            using var aes = Aes.Create();
            aes.Key = _encryptionKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            await using var crypto = new CryptoStream(output, aes.CreateEncryptor(), CryptoStreamMode.Write, leaveOpen: true);
            await input.CopyToAsync(crypto, 81920, cancellationToken);
            await crypto.FlushFinalBlockAsync(cancellationToken);
        }

        byte[] tag;
        await using (var verifyStream = new FileStream(destinationPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true))
        using (var hmac = new HMACSHA256(_authenticationKey))
        {
            tag = await hmac.ComputeHashAsync(verifyStream, cancellationToken);
        }
        await using var append = new FileStream(destinationPath, FileMode.Append, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await append.WriteAsync(tag, cancellationToken);
    }

    public async Task<byte[]> DecryptFromFileAsync(string path, CancellationToken cancellationToken)
    {
        var all = await File.ReadAllBytesAsync(path, cancellationToken);
        var minimumLength = Magic.Length + 16 + 32 + 16;
        if (all.Length < minimumLength) throw new CryptographicException("Encrypted attachment is invalid.");
        if (!all.AsSpan(0, Magic.Length).SequenceEqual(Magic)) throw new CryptographicException("Encrypted attachment header is invalid.");

        var payloadLength = all.Length - 32;
        var expectedTag = all.AsSpan(payloadLength, 32);
        using var hmac = new HMACSHA256(_authenticationKey);
        var actualTag = hmac.ComputeHash(all, 0, payloadLength);
        if (!CryptographicOperations.FixedTimeEquals(expectedTag, actualTag)) throw new CryptographicException("Attachment authentication failed.");

        var iv = all.AsSpan(Magic.Length, 16).ToArray();
        var cipherOffset = Magic.Length + 16;
        var cipherLength = payloadLength - cipherOffset;
        using var aes = Aes.Create();
        aes.Key = _encryptionKey;
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        using var cipherStream = new MemoryStream(all, cipherOffset, cipherLength, writable: false);
        using var crypto = new CryptoStream(cipherStream, aes.CreateDecryptor(), CryptoStreamMode.Read);
        using var plain = new MemoryStream();
        await crypto.CopyToAsync(plain, cancellationToken);
        return plain.ToArray();
    }
}
