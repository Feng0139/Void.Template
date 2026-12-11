namespace Void.Core.Cryptography.Encryption;

public interface IEncryptionAlgorithm : ICryptoAlgorithm
{
    string FormatPrefix { get; }

    int KeySizeBytes { get; }

    bool CanHandle(string ciphertext);

    string Encrypt(string plaintext, string purpose, string keyId, ReadOnlySpan<byte> key);

    string Decrypt(string ciphertext, string purpose, string expectedKeyId, ReadOnlySpan<byte> key);

    bool TryGetKeyId(string ciphertext, out string keyId);
}
