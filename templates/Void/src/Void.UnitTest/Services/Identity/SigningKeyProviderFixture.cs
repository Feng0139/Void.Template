using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shouldly;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Signing;
using Void.Core.Options;
using Void.Core.Services.Identity;

namespace Void.UnitTest.Services.Identity;

public sealed class SigningKeyProviderFixture : UnitTestBase
{
    private static IAlgorithmRegistry<ISigningAlgorithmHandler> CreateRegistry()
    {
        return new AlgorithmRegistry<ISigningAlgorithmHandler>(
        [
            new RsaSha256SigningHandler(),
            new EcdsaSha256SigningHandler(),
            new HmacSha256SigningHandler()
        ]);
    }

    [Fact]
    public void SingleHs256SigningKey_UsesSymmetricKey_WithEmptyPublicKeys()
    {
        var options = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            SigningKeys =
            [
                new JwtSigningKeyOptions
                {
                    Algorithm = SecurityAlgorithms.HmacSha256,
                    Secret = "0123456789abcdef0123456789abcdef",
                    IsActive = true
                }
            ]
        });

        using var provider = new SigningKeyProvider(options, CreateRegistry());

        provider.Algorithm.ShouldBe(SecurityAlgorithms.HmacSha256);
        provider.SecurityKey.KeyId.ShouldBe("symmetric");
        provider.PublicKeys.ShouldBeEmpty();
        provider.ValidationKeys.Count.ShouldBe(1);
        provider.ValidAlgorithms.ShouldBe([SecurityAlgorithms.HmacSha256]);
    }

    [Fact]
    public void SingleRs256SigningKey_DerivesKeyId_AndPublishesRsaJwk()
    {
        using var rsa = RSA.Create(2048);
        var options = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            SigningKeys =
            [
                new JwtSigningKeyOptions
                {
                    Algorithm = SecurityAlgorithms.RsaSha256,
                    PrivateKeyPem = rsa.ExportPkcs8PrivateKeyPem(),
                    IsActive = true
                }
            ]
        });

        using var provider = new SigningKeyProvider(options, CreateRegistry());

        provider.Algorithm.ShouldBe(SecurityAlgorithms.RsaSha256);
        provider.SecurityKey.KeyId.ShouldNotBeNullOrWhiteSpace();
        provider.PublicKeys.Count.ShouldBe(1);
        provider.PublicKeys[0].Kty.ShouldBe(JsonWebAlgorithmsKeyTypes.RSA);
        provider.PublicKeys[0].Alg.ShouldBe(SecurityAlgorithms.RsaSha256);
        provider.PublicKeys[0].N.ShouldNotBeNullOrWhiteSpace();
        provider.PublicKeys[0].E.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task MultiAlgorithmKeyRing_ValidatesBothOldRs256AndNewEs256Tokens_AndBlocksAlgorithmConfusion()
    {
        using var rsa = RSA.Create(2048);
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var rsaPem = rsa.ExportPkcs8PrivateKeyPem();
        var ecPem = ecdsa.ExportPkcs8PrivateKeyPem();

        // Phase 1: Old RS256 active issues a token before rotation.
        var oldOptions = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            SigningKeys =
            [
                new JwtSigningKeyOptions
                {
                    KeyId = "rsa-2025",
                    Algorithm = SecurityAlgorithms.RsaSha256,
                    PrivateKeyPem = rsaPem,
                    IsActive = true
                }
            ]
        });

        string oldRs256Token;
        using (var oldProvider = new SigningKeyProvider(oldOptions, CreateRegistry()))
        {
            oldRs256Token = SignToken(oldProvider.SecurityKey, oldProvider.Algorithm);
        }

        // Phase 2: ES256 becomes active while RS256 stays verify-only for zero-downtime rollover.
        var rotatedOptions = Microsoft.Extensions.Options.Options.Create(new JwtOptions
        {
            SigningKeys =
            [
                new JwtSigningKeyOptions
                {
                    KeyId = "rsa-2025",
                    Algorithm = SecurityAlgorithms.RsaSha256,
                    PrivateKeyPem = rsaPem,
                    IsActive = false
                },
                new JwtSigningKeyOptions
                {
                    KeyId = "ec-2026",
                    Algorithm = SecurityAlgorithms.EcdsaSha256,
                    PrivateKeyPem = ecPem,
                    IsActive = true
                }
            ]
        });

        using var rotatedProvider = new SigningKeyProvider(rotatedOptions, CreateRegistry());

        rotatedProvider.Algorithm.ShouldBe(SecurityAlgorithms.EcdsaSha256);
        rotatedProvider.SecurityKey.KeyId.ShouldBe("ec-2026");
        rotatedProvider.PublicKeys.Count.ShouldBe(2);
        rotatedProvider.PublicKeys[0].Kty.ShouldBe(JsonWebAlgorithmsKeyTypes.EllipticCurve);
        rotatedProvider.PublicKeys[0].Crv.ShouldBe(JsonWebKeyECTypes.P256);
        rotatedProvider.PublicKeys[0].X.ShouldNotBeNullOrWhiteSpace();
        rotatedProvider.PublicKeys[0].Y.ShouldNotBeNullOrWhiteSpace();
        rotatedProvider.PublicKeys[1].Kty.ShouldBe(JsonWebAlgorithmsKeyTypes.RSA);
        rotatedProvider.ValidAlgorithms.ShouldBe([SecurityAlgorithms.EcdsaSha256, SecurityAlgorithms.RsaSha256]);

        var newEs256Token = SignToken(rotatedProvider.SecurityKey, rotatedProvider.Algorithm);

        // Algorithm confusion check: mismatched (kid, alg) must yield no keys.
        rotatedProvider.ResolveValidationKeys("rsa-2025", SecurityAlgorithms.EcdsaSha256).ShouldBeEmpty();
        rotatedProvider.ResolveValidationKeys("ec-2026", SecurityAlgorithms.RsaSha256).ShouldBeEmpty();
        rotatedProvider.ResolveValidationKeys("rsa-2025", SecurityAlgorithms.HmacSha256).ShouldBeEmpty();

        // Both the legacy RS256 token and the new ES256 token validate cleanly under JsonWebTokenHandler.
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "test-issuer",
            ValidAudience = "test-audience",
            IssuerSigningKeys = rotatedProvider.ValidationKeys,
            ValidAlgorithms = rotatedProvider.ValidAlgorithms,
            IssuerSigningKeyResolver = (_, securityToken, kid, _) =>
            {
                var alg = securityToken switch
                {
                    JsonWebToken jsonWebToken => jsonWebToken.Alg,
                    JwtSecurityToken jwtSecurityToken => jwtSecurityToken.Header.Alg,
                    _ => null
                };
                return rotatedProvider.ResolveValidationKeys(kid, alg);
            }
        };

        var handler = new JsonWebTokenHandler();
        var oldResult = await handler.ValidateTokenAsync(oldRs256Token, validationParameters);
        var newResult = await handler.ValidateTokenAsync(newEs256Token, validationParameters);

        oldResult.IsValid.ShouldBeTrue();
        newResult.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void SingleLineEscapedPem_LoadsForEs256AndRs256()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var rsa = RSA.Create(2048);

        var escapedEcPem = ecdsa.ExportPkcs8PrivateKeyPem().Replace("\r\n", "\n").Replace("\n", "\\n");
        var escapedRsaPem = rsa.ExportPkcs8PrivateKeyPem().Replace("\r\n", "\n").Replace("\n", "\\n");

        using var provider = new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions
                    {
                        KeyId = "es256-env",
                        Algorithm = SecurityAlgorithms.EcdsaSha256,
                        PrivateKeyPem = escapedEcPem,
                        IsActive = true
                    },
                    new JwtSigningKeyOptions
                    {
                        KeyId = "rs256-env",
                        Algorithm = SecurityAlgorithms.RsaSha256,
                        PrivateKeyPem = escapedRsaPem,
                        IsActive = false
                    }
                ]
            }),
            CreateRegistry());

        provider.Algorithm.ShouldBe(SecurityAlgorithms.EcdsaSha256);
        provider.PublicKeys.Count.ShouldBe(2);
    }

    [Fact]
    public void PrivateKeyPath_LoadsPemFilesForEs256AndRs256()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var rsa = RSA.Create(2048);

        var ecPath = Path.Combine(Path.GetTempPath(), $"void-test-ec-{Guid.NewGuid():N}.pem");
        var rsaPath = Path.Combine(Path.GetTempPath(), $"void-test-rsa-{Guid.NewGuid():N}.pem");

        try
        {
            File.WriteAllText(ecPath, ecdsa.ExportPkcs8PrivateKeyPem());
            File.WriteAllText(rsaPath, rsa.ExportPkcs8PrivateKeyPem());

            using var provider = new SigningKeyProvider(
                Microsoft.Extensions.Options.Options.Create(new JwtOptions
                {
                    SigningKeys =
                    [
                        new JwtSigningKeyOptions
                        {
                            KeyId = "es256-file",
                            Algorithm = SecurityAlgorithms.EcdsaSha256,
                            PrivateKeyPath = ecPath,
                            IsActive = true
                        },
                        new JwtSigningKeyOptions
                        {
                            KeyId = "rs256-file",
                            Algorithm = SecurityAlgorithms.RsaSha256,
                            PrivateKeyPath = rsaPath,
                            IsActive = false
                        }
                    ]
                }),
                CreateRegistry());

            provider.Algorithm.ShouldBe(SecurityAlgorithms.EcdsaSha256);
            provider.PublicKeys.Count.ShouldBe(2);
        }
        finally
        {
            if (File.Exists(ecPath)) File.Delete(ecPath);
            if (File.Exists(rsaPath)) File.Delete(rsaPath);
        }
    }

    [Fact]
    public void PrivateKeyPath_WhenFileMissing_ThrowsInvalidOperationException()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"void-missing-{Guid.NewGuid():N}.pem");

        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions
                    {
                        Algorithm = SecurityAlgorithms.EcdsaSha256,
                        PrivateKeyPath = missingPath,
                        IsActive = true
                    }
                ]
            }),
            CreateRegistry()));
    }

    [Fact]
    public void InvalidKeyRingConfigurations_ThrowOnStartup()
    {
        using var ecdsaP384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var secret = "0123456789abcdef0123456789abcdef";

        // Empty SigningKeys
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions()),
            CreateRegistry()));

        // Zero active keys
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions { KeyId = "k1", Algorithm = SecurityAlgorithms.HmacSha256, Secret = secret, IsActive = false }
                ]
            }),
            CreateRegistry()));

        // Two active keys
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions { KeyId = "k1", Algorithm = SecurityAlgorithms.HmacSha256, Secret = secret, IsActive = true },
                    new JwtSigningKeyOptions { KeyId = "k2", Algorithm = SecurityAlgorithms.HmacSha256, Secret = secret, IsActive = true }
                ]
            }),
            CreateRegistry()));

        // Duplicate KeyId
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions { KeyId = "same", Algorithm = SecurityAlgorithms.HmacSha256, Secret = secret, IsActive = true },
                    new JwtSigningKeyOptions { KeyId = "same", Algorithm = SecurityAlgorithms.HmacSha256, Secret = secret, IsActive = false }
                ]
            }),
            CreateRegistry()));

        // Unsupported algorithm
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions { KeyId = "k1", Algorithm = "ML-DSA-999", Secret = secret, IsActive = true }
                ]
            }),
            CreateRegistry()));

        // Wrong EC curve for ES256
        Should.Throw<InvalidOperationException>(() => new SigningKeyProvider(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions
            {
                SigningKeys =
                [
                    new JwtSigningKeyOptions
                    {
                        KeyId = "ec-384",
                        Algorithm = SecurityAlgorithms.EcdsaSha256,
                        PrivateKeyPem = ecdsaP384.ExportPkcs8PrivateKeyPem(),
                        IsActive = true
                    }
                ]
            }),
            CreateRegistry()));
    }

    private static string SignToken(SecurityKey key, string algorithm)
    {
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            issuer: "test-issuer",
            audience: "test-audience",
            claims: [new Claim("sub", "user-1")],
            notBefore: now.AddMinutes(-1),
            expires: now.AddMinutes(30),
            signingCredentials: new SigningCredentials(key, algorithm));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
