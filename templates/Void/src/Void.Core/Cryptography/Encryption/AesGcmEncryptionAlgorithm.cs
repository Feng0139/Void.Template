using System.Security.Cryptography;
using System.Text;

namespace Void.Core.Cryptography.Encryption;

public sealed class AesGcmEncryptionAlgorithm : IEncryptionAlgorithm
{
    public const string AlgorithmName = "aes-256-gcm";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public string AlgorithmId => AlgorithmName;

    public string FormatPrefix => "v1";

    public int KeySizeBytes => 32;

    public bool CanHandle(string ciphertext)
    {
        return !string.IsNullOrWhiteSpace(ciphertext)
               && ciphertext.StartsWith($"{FormatPrefix}.", StringComparison.Ordinal);
    }

    public string Encrypt(string plaintext, string purpose, string keyId, ReadOnlySpan<byte> key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaintext);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);

        if (key.Length != KeySizeBytes)
            throw new CryptographicException($"Encryption key '{keyId}' must be {KeySizeBytes} bytes.");

        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var encryptedBytes = new byte[plaintextBytes.Length];
        var tag = new byte[TagSize];
        var associatedData = BuildAssociatedData(keyId, purpose);

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintextBytes, encryptedBytes, tag, associatedData);

            var payload = new byte[NonceSize + TagSize + encryptedBytes.Length];
            nonce.CopyTo(payload, 0);
            tag.CopyTo(payload, NonceSize);
            encryptedBytes.CopyTo(payload, NonceSize + TagSize);

            return $"{FormatPrefix}.{keyId}.{Convert.ToBase64String(payload)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    public string Decrypt(string ciphertext, string purpose, string expectedKeyId, ReadOnlySpan<byte> key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ciphertext);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedKeyId);

        if (!TryParse(ciphertext, out var keyId, out var payload))
            throw new CryptographicException("Encrypted payload format is invalid.");

        if (!string.Equals(keyId, expectedKeyId, StringComparison.Ordinal))
            throw new CryptographicException($"Encrypted payload KeyId '{keyId}' does not match expected key.");

        if (key.Length != KeySizeBytes)
            throw new CryptographicException($"Encryption key '{keyId}' must be {KeySizeBytes} bytes.");

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var encryptedBytes = payload.AsSpan(NonceSize + TagSize);
        var plaintext = new byte[encryptedBytes.Length];
        var associatedData = BuildAssociatedData(keyId, purpose);

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, encryptedBytes, tag, plaintext, associatedData);

            return Encoding.UTF8.GetString(plaintext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public bool TryGetKeyId(string ciphertext, out string keyId)
    {
        keyId = string.Empty;
        if (!TryParse(ciphertext, out var parsedKeyId, out _))
            return false;

        keyId = parsedKeyId;
        return true;
    }

    private bool TryParse(string ciphertext, out string keyId, out byte[] payload)
    {
        keyId = string.Empty;
        payload = [];

        if (string.IsNullOrWhiteSpace(ciphertext))
            return false;

        var parts = ciphertext.Split('.');
        if (parts.Length != 3
            || parts[0] != FormatPrefix
            || string.IsNullOrWhiteSpace(parts[1])
            || string.IsNullOrWhiteSpace(parts[2]))
            return false;

        try
        {
            var decoded = Convert.FromBase64String(parts[2]);
            if (decoded.Length <= NonceSize + TagSize)
                return false;

            keyId = parts[1];
            payload = decoded;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private byte[] BuildAssociatedData(string keyId, string purpose)
    {
        return Encoding.UTF8.GetBytes($"{AlgorithmId}:{keyId}:{purpose}");
    }
}
