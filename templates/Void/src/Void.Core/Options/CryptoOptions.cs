namespace Void.Core.Options;

public sealed class CryptoOptions
{
    public PasswordHashingOptions PasswordHashing { get; init; } = new();

    /// <summary>
    /// Symmetric encryption key ring for reversible secret encryption and zero-downtime key/algorithm rotation.
    /// Must contain at least one key and exactly one entry with <see cref="EncryptionKeyOptions.IsActive"/> = true;
    /// inactive entries remain accepted for decrypting historical ciphertexts.
    /// </summary>
    public List<EncryptionKeyOptions> EncryptionKeys { get; init; } = [];
}

public sealed class PasswordHashingOptions
{
    public string ActiveAlgorithm { get; init; } = "pbkdf2-sha256";

    public int Pbkdf2Sha256Iterations { get; init; } = 210_000;

    public int Pbkdf2Sha512Iterations { get; init; } = 210_000;
}

public sealed class EncryptionKeyOptions
{
    public string KeyId { get; init; } = string.Empty;

    /// <summary>Symmetric encryption algorithm, e.g. <c>aes-256-gcm</c>.</summary>
    public string Algorithm { get; init; } = string.Empty;

    /// <summary>
    /// Symmetric secret with at least 32 characters (e.g. direct output of <c>openssl rand -base64 32</c>),
    /// deterministically derived via HKDF-SHA256 to match <see cref="Algorithm"/>'s key size.
    /// </summary>
    public string Secret { get; init; } = string.Empty;

    /// <summary>True for the single key currently used to encrypt new secrets.</summary>
    public bool IsActive { get; init; }
}
