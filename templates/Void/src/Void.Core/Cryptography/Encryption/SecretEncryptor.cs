using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Void.Core.Options;

namespace Void.Core.Cryptography.Encryption;

public interface ISecretEncryptor
{
    string Encrypt(string plaintext, string purpose);

    string Decrypt(string ciphertext, string purpose);

    bool NeedsReencrypt(string ciphertext);
}

public sealed class SecretEncryptor : ISecretEncryptor, IDisposable
{
    private const int MinSecretLength = 32;

    private readonly IAlgorithmRegistry<IEncryptionAlgorithm> _algorithms;
    private readonly Dictionary<string, LoadedEncryptionKey> _keys;
    private readonly LoadedEncryptionKey _activeKey;
    private bool _disposed;

    public SecretEncryptor(
        IAlgorithmRegistry<IEncryptionAlgorithm> algorithms,
        IOptions<CryptoOptions> options)
    {
        _algorithms = algorithms;

        var configuredKeys = options.Value.EncryptionKeys;
        if (configuredKeys is null || configuredKeys.Count == 0)
            throw new InvalidOperationException(
                "Crypto:EncryptionKeys must contain at least one key.");

        _keys = new Dictionary<string, LoadedEncryptionKey>(StringComparer.Ordinal);
        LoadedEncryptionKey? activeKey = null;

        try
        {
            foreach (var entry in configuredKeys)
            {
                if (string.IsNullOrWhiteSpace(entry.KeyId))
                    throw new InvalidOperationException(
                        "Each Crypto:EncryptionKeys entry must specify a non-empty KeyId.");

                var keyId = entry.KeyId.Trim();
                if (keyId.Contains('.'))
                    throw new InvalidOperationException(
                        $"Crypto:EncryptionKeys KeyId '{keyId}' must not contain '.'.");

                var algorithm = _algorithms.Resolve(entry.Algorithm);
                var keyBytes = ResolveKeyBytes(keyId, algorithm.AlgorithmId, entry.Secret, algorithm.KeySizeBytes);
                var loaded = new LoadedEncryptionKey(keyId, algorithm, keyBytes);

                if (!_keys.TryAdd(keyId, loaded))
                {
                    CryptographicOperations.ZeroMemory(keyBytes);
                    throw new InvalidOperationException(
                        $"Duplicate Crypto:EncryptionKeys KeyId '{keyId}'.");
                }

                if (entry.IsActive)
                {
                    if (activeKey is not null)
                        throw new InvalidOperationException(
                            "Crypto:EncryptionKeys must have exactly one key with IsActive = true.");

                    activeKey = loaded;
                }
            }

            _activeKey = activeKey ?? throw new InvalidOperationException(
                "Crypto:EncryptionKeys must have exactly one key with IsActive = true.");
        }
        catch
        {
            ZeroKeys();
            throw;
        }
    }

    public string Encrypt(string plaintext, string purpose)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _activeKey.Algorithm.Encrypt(plaintext, purpose, _activeKey.KeyId, _activeKey.KeyBytes);
    }

    public string Decrypt(string ciphertext, string purpose)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(ciphertext))
            throw new CryptographicException("Encrypted payload cannot be empty.");

        var algorithm = _algorithms.All.FirstOrDefault(item => item.CanHandle(ciphertext))
            ?? throw new CryptographicException("Unsupported encrypted payload format.");

        if (!algorithm.TryGetKeyId(ciphertext, out var keyId))
            throw new CryptographicException("Encrypted payload format is invalid.");

        if (!_keys.TryGetValue(keyId, out var loadedKey))
            throw new CryptographicException($"Encryption key '{keyId}' was not found.");

        // Enforce strict (keyId, algorithm) binding to prevent cross-algorithm key reuse.
        if (!string.Equals(loadedKey.Algorithm.AlgorithmId, algorithm.AlgorithmId, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException(
                $"Encryption key '{keyId}' is bound to '{loadedKey.Algorithm.AlgorithmId}', not '{algorithm.AlgorithmId}'.");

        return algorithm.Decrypt(ciphertext, purpose, loadedKey.KeyId, loadedKey.KeyBytes);
    }

    public bool NeedsReencrypt(string ciphertext)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (string.IsNullOrWhiteSpace(ciphertext))
            return false;

        var algorithm = _algorithms.All.FirstOrDefault(item => item.CanHandle(ciphertext));
        if (algorithm is null)
            return false;

        if (!string.Equals(algorithm.AlgorithmId, _activeKey.Algorithm.AlgorithmId, StringComparison.OrdinalIgnoreCase))
            return true;

        return !algorithm.TryGetKeyId(ciphertext, out var keyId)
               || !string.Equals(keyId, _activeKey.KeyId, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ZeroKeys();
    }

    private void ZeroKeys()
    {
        foreach (var loaded in _keys.Values)
            CryptographicOperations.ZeroMemory(loaded.KeyBytes);

        _keys.Clear();
    }

    private static byte[] ResolveKeyBytes(string keyId, string algorithmId, string rawSecret, int expectedKeySizeBytes)
    {
        if (string.IsNullOrWhiteSpace(rawSecret) || rawSecret.Trim().Length < MinSecretLength)
            throw new InvalidOperationException(
                $"Crypto:EncryptionKeys secret '{keyId}' requires at least {MinSecretLength} characters.");

        var ikm = Encoding.UTF8.GetBytes(rawSecret.Trim());
        var info = Encoding.UTF8.GetBytes($"void:encryption:{algorithmId}:{keyId}");
        try
        {
            return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, expectedKeySizeBytes, info: info);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(ikm);
        }
    }

    private sealed record LoadedEncryptionKey(
        string KeyId,
        IEncryptionAlgorithm Algorithm,
        byte[] KeyBytes);
}
