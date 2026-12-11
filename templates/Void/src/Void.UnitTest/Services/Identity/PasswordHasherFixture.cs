using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Void.Core.Cryptography;
using Void.Core.Cryptography.PasswordHashing;
using Void.Core.Cryptography.Signing;
using Void.Core.DependencyInjection;
using Void.Core.Options;
using Void.Core.Services.Identity;

namespace Void.UnitTest.Services.Identity;

public sealed class PasswordHasherFixture : UnitTestBase
{
    [Fact]
    public void DefaultHasher_HashesAsV1_Verifies_AndDoesNotNeedRehash()
    {
        var hasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha256PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 10_000,
            Pbkdf2Sha512Iterations = 10_000
        });

        var hash = hasher.Hash("Password123!");

        hash.ShouldStartWith("v1.10000.");
        hasher.Verify("Password123!", hash).ShouldBeTrue();
        hasher.Verify("WrongPassword!", hash).ShouldBeFalse();
        hasher.NeedsRehash(hash).ShouldBeFalse();
        hasher.DummyHash.ShouldStartWith("v1.10000.");
    }

    [Fact]
    public void SwitchingActiveAlgorithm_VerifiesLegacyV1Hash_AndFlagsNeedsRehash()
    {
        var v1Hasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha256PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 10_000,
            Pbkdf2Sha512Iterations = 10_000
        });
        var legacyHash = v1Hasher.Hash("Password123!");

        var v2Hasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha512PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 10_000,
            Pbkdf2Sha512Iterations = 10_000
        });

        // Legacy v1 hash still verifies seamlessly, and triggers lazy upgrade.
        v2Hasher.Verify("Password123!", legacyHash).ShouldBeTrue();
        v2Hasher.NeedsRehash(legacyHash).ShouldBeTrue();

        var upgradedHash = v2Hasher.Hash("Password123!");
        upgradedHash.ShouldStartWith("v2.10000.");
        v2Hasher.Verify("Password123!", upgradedHash).ShouldBeTrue();
        v2Hasher.NeedsRehash(upgradedHash).ShouldBeFalse();
    }

    [Fact]
    public void IncreasingIterations_FlagsExistingSameAlgorithmHashForRehash()
    {
        var oldHasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha256PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 10_000,
            Pbkdf2Sha512Iterations = 10_000
        });
        var hash = oldHasher.Hash("Password123!");

        var strongerHasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha256PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 20_000,
            Pbkdf2Sha512Iterations = 20_000
        });

        strongerHasher.Verify("Password123!", hash).ShouldBeTrue();
        strongerHasher.NeedsRehash(hash).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("v99.10000.aaaa.bbbb")]
    [InlineData("v1.not-a-number.aaaa.bbbb")]
    [InlineData("v1.10000.not-base64!.bbbb")]
    public void VerifyAndNeedsRehash_ReturnFalseForMalformedOrUnknownHashes(string malformedHash)
    {
        var hasher = CreateHasher(new PasswordHashingOptions
        {
            ActiveAlgorithm = Pbkdf2Sha256PasswordHashAlgorithm.AlgorithmName,
            Pbkdf2Sha256Iterations = 10_000,
            Pbkdf2Sha512Iterations = 10_000
        });

        hasher.Verify("Password123!", malformedHash).ShouldBeFalse();
        hasher.NeedsRehash(malformedHash).ShouldBeFalse();
    }

    [Fact]
    public void AddCore_WiresCryptographyRegistriesAndProvidersFromConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=localhost;Database=test",
                ["Jwt:Mode"] = "Issuer",
                ["Jwt:Issuer"] = "Void.Test",
                ["Jwt:Audience"] = "Void.Client",
                ["Jwt:SigningKeys:0:KeyId"] = "default-hs256",
                ["Jwt:SigningKeys:0:Algorithm"] = "HS256",
                ["Jwt:SigningKeys:0:Secret"] = "0123456789abcdef0123456789abcdef",
                ["Jwt:SigningKeys:0:IsActive"] = "true",
                ["Crypto:PasswordHashing:ActiveAlgorithm"] = "pbkdf2-sha512",
                ["Crypto:PasswordHashing:Pbkdf2Sha512Iterations"] = "10000"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddCore(configuration);
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        using var provider = services.BuildServiceProvider();

        var hashRegistry = provider.GetRequiredService<IActiveAlgorithmRegistry<IPasswordHashAlgorithm>>();
        hashRegistry.Active.AlgorithmId.ShouldBe("pbkdf2-sha512");
        hashRegistry.All.Count.ShouldBe(2);

        var hasher = provider.GetRequiredService<IPasswordHasher>();
        hasher.Hash("Password123!").ShouldStartWith("v2.10000.");

        var signingRegistry = provider.GetRequiredService<IAlgorithmRegistry<ISigningAlgorithmHandler>>();
        signingRegistry.All.Count.ShouldBe(3);

        var signingKeyProvider = provider.GetRequiredService<ISigningKeyProvider>();
        signingKeyProvider.Algorithm.ShouldBe("HS256");
    }

    private static PasswordHasher CreateHasher(PasswordHashingOptions passwordHashingOptions)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new CryptoOptions
        {
            PasswordHashing = passwordHashingOptions
        });

        IPasswordHashAlgorithm[] algorithms =
        [
            new Pbkdf2Sha256PasswordHashAlgorithm(options),
            new Pbkdf2Sha512PasswordHashAlgorithm(options)
        ];

        var registry = new ActiveAlgorithmRegistry<IPasswordHashAlgorithm>(
            algorithms,
            passwordHashingOptions.ActiveAlgorithm);

        return new PasswordHasher(registry);
    }
}
