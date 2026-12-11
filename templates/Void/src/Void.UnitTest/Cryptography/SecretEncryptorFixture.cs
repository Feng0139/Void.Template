using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Shouldly;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Encryption;
using Void.Core.Options;

namespace Void.UnitTest.Cryptography;

public sealed class SecretEncryptorFixture
{
    private const string Key1 = "PLEASE_ENTER_32_CHAR_ENCRYPT_KEY";
    private const string Key2 = "QU5PVEhFUl8zMl9CWVRFX1JPVEFURURfU0VDUkVUXzE=";

    [Fact]
    public void EncryptAndDecrypt_RoundTripsWithRandomizedCiphertext()
    {
        using var encryptor = CreateEncryptor(Key("k1", Key1, true));

        var first = encryptor.Encrypt("provider-access-token", "oauth:client:access_token");
        var second = encryptor.Encrypt("provider-access-token", "oauth:client:access_token");

        first.ShouldStartWith("v1.k1.");
        first.ShouldNotBe(second);
        first.ShouldNotContain("provider-access-token");
        encryptor.Decrypt(first, "oauth:client:access_token").ShouldBe("provider-access-token");
        encryptor.Decrypt(second, "oauth:client:access_token").ShouldBe("provider-access-token");
        encryptor.NeedsReencrypt(first).ShouldBeFalse();
    }

    [Fact]
    public void Decrypt_WithDifferentPurpose_ThrowsCryptographicException()
    {
        using var encryptor = CreateEncryptor(Key("k1", Key1, true));

        var ciphertext = encryptor.Encrypt("secret-token", "oauth:client:access_token");

        Should.Throw<CryptographicException>(() =>
            encryptor.Decrypt(ciphertext, "oauth:client:refresh_token"));
    }

    [Fact]
    public void Decrypt_WhenCiphertextTampered_ThrowsCryptographicException()
    {
        using var encryptor = CreateEncryptor(Key("k1", Key1, true));

        var ciphertext = encryptor.Encrypt("secret-token", "oauth:client:access_token");
        var parts = ciphertext.Split('.');
        var payload = Convert.FromBase64String(parts[2]);
        payload[^1] ^= 0xFF;
        var tampered = $"{parts[0]}.{parts[1]}.{Convert.ToBase64String(payload)}";

        Should.Throw<CryptographicException>(() =>
            encryptor.Decrypt(tampered, "oauth:client:access_token"));
    }

    [Fact]
    public void KeyRotation_DecryptsOldKeyAndFlagsNeedsReencrypt()
    {
        using var oldEncryptor = CreateEncryptor(Key("k1", Key1, true));
        var oldCiphertext = oldEncryptor.Encrypt("legacy-token", "oauth:client:access_token");

        using var rotatedEncryptor = CreateEncryptor(
            Key("k1", Key1, false),
            Key("k2", Key2, true));

        rotatedEncryptor.Decrypt(oldCiphertext, "oauth:client:access_token").ShouldBe("legacy-token");
        rotatedEncryptor.NeedsReencrypt(oldCiphertext).ShouldBeTrue();

        var reencrypted = rotatedEncryptor.Encrypt("legacy-token", "oauth:client:access_token");
        reencrypted.ShouldStartWith("v1.k2.");
        rotatedEncryptor.NeedsReencrypt(reencrypted).ShouldBeFalse();
        rotatedEncryptor.Decrypt(reencrypted, "oauth:client:access_token").ShouldBe("legacy-token");
    }

    [Fact]
    public void Constructor_WhenKeyRingInvalid_ThrowsInvalidOperationException()
    {
        Should.Throw<InvalidOperationException>(() => CreateEncryptor());

        Should.Throw<InvalidOperationException>(() => CreateEncryptor(Key("k1", Key1, false)));

        Should.Throw<InvalidOperationException>(() => CreateEncryptor(
            Key("k1", Key1, true),
            Key("k2", Key2, true)));

        Should.Throw<InvalidOperationException>(() => CreateEncryptor(
            Key("k1", "too-short-secret", true)));

        Should.Throw<InvalidOperationException>(() => CreateEncryptor(
            new EncryptionKeyOptions { KeyId = "k1", Algorithm = "unknown-alg", Secret = Key1, IsActive = true }));
    }

    private static EncryptionKeyOptions Key(string keyId, string secret, bool isActive)
    {
        return new EncryptionKeyOptions
        {
            KeyId = keyId,
            Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName,
            Secret = secret,
            IsActive = isActive
        };
    }

    private static SecretEncryptor CreateEncryptor(params EncryptionKeyOptions[] keys)
    {
        var options = Options.Create(new CryptoOptions
        {
            EncryptionKeys = [.. keys]
        });

        var registry = new AlgorithmRegistry<IEncryptionAlgorithm>(
            [new AesGcmEncryptionAlgorithm()]);

        return new SecretEncryptor(registry, options);
    }
}
