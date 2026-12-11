using Microsoft.Extensions.Options;
using Shouldly;
using Void.Core.Options;
using Void.Core.Services.Identity;

namespace Void.UnitTest.Services.Identity;

public sealed class TotpServiceFixture
{
    // RFC 6238 ASCII "12345678901234567890" encoded in Base32.
    private const string RfcTestSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Fact]
    public void GenerateSecret_ReturnsValidBase32Secrets()
    {
        var service = CreateService(DateTimeOffset.UtcNow);

        var first = service.GenerateSecret();
        var second = service.GenerateSecret();

        first.Length.ShouldBe(32);
        second.Length.ShouldBe(32);
        first.ShouldNotBe(second);
    }

    [Fact]
    public void TryVerifyCode_MatchesRfc6238TestVectorAndRespectsDrift()
    {
        // RFC 6238 SHA-1 test vector: T = 59s -> step 1 -> 8-digit 94287082 -> 6-digit 287082.
        var atStep1 = DateTimeOffset.FromUnixTimeSeconds(59);
        var service = CreateService(atStep1, drift: 1);

        service.TryVerifyCode(RfcTestSecret, "287082", out var matchedStep).ShouldBeTrue();
        matchedStep.ShouldBe(1);

        // Step 2 (t = 60s) is within +1 drift of step 1, while step 3 (t = 90s) is outside ±1 drift.
        var atStep2 = DateTimeOffset.FromUnixTimeSeconds(60);
        CreateService(atStep2, drift: 1).TryVerifyCode(RfcTestSecret, "287082", out var driftStep).ShouldBeTrue();
        driftStep.ShouldBe(1);

        var atStep3 = DateTimeOffset.FromUnixTimeSeconds(90);
        CreateService(atStep3, drift: 1).TryVerifyCode(RfcTestSecret, "287082", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    public void TryVerifyCode_WithMalformedCode_ReturnsFalse(string? code)
    {
        var service = CreateService(DateTimeOffset.FromUnixTimeSeconds(59));

        service.TryVerifyCode(RfcTestSecret, code, out _).ShouldBeFalse();
    }

    [Fact]
    public void CreateOtpAuthUri_FormatsStandardTotpUri()
    {
        var service = CreateService(DateTimeOffset.UtcNow);

        var uri = service.CreateOtpAuthUri("Void Identity", "alice", RfcTestSecret);

        uri.ShouldStartWith("otpauth://totp/");
        uri.ShouldContain($"secret={RfcTestSecret}");
        uri.ShouldContain("issuer=Void%20Identity");
        uri.ShouldContain("algorithm=SHA1&digits=6&period=30");
    }

    private static TotpService CreateService(DateTimeOffset utcNow, int drift = 1)
    {
        return new TotpService(
            new FakeTimeProvider(utcNow),
            Options.Create(new TwoFactorOptions { AllowedTimeStepDrift = drift }));
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
