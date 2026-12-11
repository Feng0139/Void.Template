using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Void.Core.DependencyInjection;
using Void.Core.Options;

namespace Void.Core.Services.Identity;

public interface ITotpService
{
    string GenerateSecret();

    bool TryVerifyCode(string secret, string? code, out long matchedTimeStep);

    string CreateOtpAuthUri(string issuer, string accountName, string secret);
}

public sealed class TotpService(
    TimeProvider timeProvider,
    IOptions<TwoFactorOptions> options)
    : ITotpService, ISingletonDependency
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int SecretSizeBytes = 20;
    private const int TimeStepSeconds = 30;
    private const int CodeDigits = 6;

    public string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(SecretSizeBytes);
        try
        {
            return Base32Encode(bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public bool TryVerifyCode(string secret, string? code, out long matchedTimeStep)
    {
        matchedTimeStep = 0;

        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(code))
            return false;

        var trimmedCode = code.Trim();
        if (trimmedCode.Length != CodeDigits || trimmedCode.Any(character => character is < '0' or > '9'))
            return false;

        var drift = Math.Max(0, options.Value.AllowedTimeStepDrift);
        var currentStep = timeProvider.GetUtcNow().ToUnixTimeSeconds() / TimeStepSeconds;

        var key = Base32Decode(secret);
        try
        {
            for (var offset = -drift; offset <= drift; offset++)
            {
                var candidateStep = currentStep + offset;
                if (candidateStep < 0)
                    continue;

                var expected = GenerateCode(key, candidateStep);
                if (FixedTimeEquals(expected, trimmedCode))
                {
                    matchedTimeStep = candidateStep;
                    return true;
                }
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }

        return false;
    }

    public string CreateOtpAuthUri(string issuer, string accountName, string secret)
    {
        var label = Uri.EscapeDataString($"{issuer}:{accountName}");
        return $"otpauth://totp/{label}?secret={secret}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits={CodeDigits}&period={TimeStepSeconds}";
    }

    private static string GenerateCode(byte[] key, long timeStep)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, timeStep);

        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        try
        {
            HMACSHA1.HashData(key, counter, hash);
            var offset = hash[^1] & 0x0f;
            var binaryCode = BinaryPrimitives.ReadInt32BigEndian(hash.Slice(offset, sizeof(int))) & 0x7fffffff;
            return (binaryCode % 1_000_000).ToString("D6");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    private static bool FixedTimeEquals(string expected, string actual)
    {
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(actual));
    }

    private static string Base32Encode(ReadOnlySpan<byte> bytes)
    {
        var result = new StringBuilder((bytes.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsLeft = 0;

        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bitsLeft += 8;

            while (bitsLeft >= 5)
            {
                result.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 31]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
            result.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 31]);

        return result.ToString();
    }

    private static byte[] Base32Decode(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        var cleaned = value.Trim().TrimEnd('=');
        var output = new byte[cleaned.Length * 5 / 8];
        var buffer = 0;
        var bitsLeft = 0;
        var outputIndex = 0;

        foreach (var character in cleaned)
        {
            var digit = Base32Alphabet.IndexOf(char.ToUpperInvariant(character));
            if (digit < 0)
                throw new FormatException("The TOTP secret is not valid Base32.");

            buffer = (buffer << 5) | digit;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output[outputIndex++] = (byte)(buffer >> (bitsLeft - 8));
                bitsLeft -= 8;
            }
        }

        return output;
    }
}
