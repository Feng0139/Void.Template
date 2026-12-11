using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Void.Core.Options;

namespace Void.Core.Cryptography.PasswordHashing;

public abstract class Pbkdf2PasswordHashAlgorithmBase : IPasswordHashAlgorithm
{
    private const int SaltSize = 16;
    private const int HashSize = 32;

    protected Pbkdf2PasswordHashAlgorithmBase(string algorithmId, string formatPrefix, HashAlgorithmName hashAlgorithmName, int iterations)
    {
        if (iterations <= 0)
            throw new InvalidOperationException(
                $"Crypto:PasswordHashing iterations for '{algorithmId}' must be greater than 0.");

        AlgorithmId = algorithmId;
        FormatPrefix = formatPrefix;
        HashAlgorithmName = hashAlgorithmName;
        Iterations = iterations;
    }

    public string AlgorithmId { get; }

    public string FormatPrefix { get; }

    protected HashAlgorithmName HashAlgorithmName { get; }

    protected int Iterations { get; }

    public bool CanHandle(string passwordHash)
    {
        return !string.IsNullOrWhiteSpace(passwordHash)
               && passwordHash.StartsWith($"{FormatPrefix}.", StringComparison.Ordinal);
    }

    public string Hash(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName, HashSize);

        return $"{FormatPrefix}.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || !TryParse(passwordHash, out var iterations, out var salt, out var expected))
            return false;

        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public bool NeedsRehash(string passwordHash)
    {
        if (!TryParse(passwordHash, out var iterations, out _, out var expected))
            return false;

        return iterations < Iterations || expected.Length != HashSize;
    }

    private bool TryParse(string passwordHash, out int iterations, out byte[] salt, out byte[] expected)
    {
        iterations = 0;
        salt = [];
        expected = [];

        if (string.IsNullOrWhiteSpace(passwordHash))
            return false;

        var parts = passwordHash.Split('.');
        if (parts.Length != 4 || parts[0] != FormatPrefix || !int.TryParse(parts[1], out iterations) || iterations <= 0)
            return false;

        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
            return salt.Length > 0 && expected.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class Pbkdf2Sha256PasswordHashAlgorithm(IOptions<CryptoOptions> options)
    : Pbkdf2PasswordHashAlgorithmBase(
        AlgorithmName,
        "v1",
        HashAlgorithmName.SHA256,
        options.Value.PasswordHashing.Pbkdf2Sha256Iterations)
{
    public const string AlgorithmName = "pbkdf2-sha256";
}

public sealed class Pbkdf2Sha512PasswordHashAlgorithm(IOptions<CryptoOptions> options)
    : Pbkdf2PasswordHashAlgorithmBase(
        AlgorithmName,
        "v2",
        HashAlgorithmName.SHA512,
        options.Value.PasswordHashing.Pbkdf2Sha512Iterations)
{
    public const string AlgorithmName = "pbkdf2-sha512";
}
