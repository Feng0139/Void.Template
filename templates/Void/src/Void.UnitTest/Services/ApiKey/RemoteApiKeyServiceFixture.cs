using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Void.Api.Authentication.ApiKey;
using Void.Core.Caching;
using Void.Core.Options;
using Void.Core.Services.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Enum.ApiKey;

namespace Void.UnitTest.Services.ApiKey;

public sealed class RemoteApiKeyServiceFixture : UnitTestBase
{
    private readonly IRemoteApiKeyClient _remoteClient = SubstituteFor<IRemoteApiKeyClient>();
    private readonly ICacheManager _cacheManager = SubstituteFor<ICacheManager>();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero));
    private readonly ILogger<RemoteApiKeyService> _logger = SubstituteFor<ILogger<RemoteApiKeyService>>();

    private RemoteApiKeyService CreateSut(int cacheTtlSeconds = 30)
    {
        return new RemoteApiKeyService(
            _remoteClient,
            _cacheManager,
            Options.Create(new ApiKeyOptions
            {
                CenterBaseUrl = "https://auth.example.com",
                CenterApiKey = "sk_center",
                CacheTtlSeconds = cacheTtlSeconds
            }),
            _timeProvider,
            _logger);
    }

    [Fact]
    public async Task ResolveAsync_CachesValidKeyUnderSha256Hash_AndAvoidsRepeatCenterCalls()
    {
        var ct = TestContext.Current.CancellationToken;
        var rawKey = "uk_secret_raw_token_value";
        var keyId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var cacheStore = new Dictionary<string, (ApiKeyVerificationResultDto Value, TimeSpan? Expiry)>();

        _cacheManager.GetAsync<ApiKeyVerificationResultDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(
                cacheStore.TryGetValue(call.ArgAt<string>(0), out var entry) ? entry.Value : null));
        _cacheManager.SetAsync(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                cacheStore[call.ArgAt<string>(0)] = (
                    (ApiKeyVerificationResultDto)call.ArgAt<object>(1),
                    call.ArgAt<TimeSpan?>(2));
                return Task.CompletedTask;
            });

        _remoteClient.VerifyApiKeyAsync(rawKey, Arg.Any<CancellationToken>())
            .Returns(new ApiKeyVerificationResultDto(
                true, ApiKeyKind.User, keyId, accountId, "alice", _timeProvider.GetUtcNow().AddHours(1)));

        var sut = CreateSut(cacheTtlSeconds: 45);

        var first = await sut.ResolveAsync(rawKey, ct);
        var second = await sut.ResolveAsync(rawKey, ct);

        first.ShouldNotBeNull();
        first.Kind.ShouldBe(ApiKeyKind.User);
        first.KeyId.ShouldBe(keyId);
        first.AccountId.ShouldBe(accountId);
        first.Name.ShouldBe("alice");
        second.ShouldBe(first);

        await _remoteClient.Received(1).VerifyApiKeyAsync(rawKey, Arg.Any<CancellationToken>());

        var expectedCacheKey = RemoteApiKeyService.BuildCacheKey(rawKey);
        expectedCacheKey.ShouldNotContain(rawKey);
        cacheStore.ShouldContainKey(expectedCacheKey);
        cacheStore[expectedCacheKey].Expiry.ShouldBe(TimeSpan.FromSeconds(45));
    }

    [Fact]
    public async Task ResolveAsync_ClampsCacheTtlToRemainingKeyLifetime()
    {
        var ct = TestContext.Current.CancellationToken;
        var rawKey = "sk_expiring_soon";
        var keyId = Guid.NewGuid();
        TimeSpan? capturedExpiry = null;

        _cacheManager.GetAsync<ApiKeyVerificationResultDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ApiKeyVerificationResultDto?)null);
        _cacheManager.SetAsync(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                capturedExpiry = call.ArgAt<TimeSpan?>(2);
                return Task.CompletedTask;
            });

        _remoteClient.VerifyApiKeyAsync(rawKey, Arg.Any<CancellationToken>())
            .Returns(new ApiKeyVerificationResultDto(
                true, ApiKeyKind.System, keyId, null, "void-bot", _timeProvider.GetUtcNow().AddSeconds(7)));

        var sut = CreateSut(cacheTtlSeconds: 60);
        var identity = await sut.ResolveAsync(rawKey, ct);

        identity.ShouldNotBeNull();
        identity.Kind.ShouldBe(ApiKeyKind.System);
        identity.AccountId.ShouldBeNull();
        capturedExpiry.ShouldBe(TimeSpan.FromSeconds(7));
    }

    [Fact]
    public async Task ResolveAsync_DoesNotCacheInvalidKeys_AndFailsClosedOnCenterError()
    {
        var ct = TestContext.Current.CancellationToken;
        _cacheManager.GetAsync<ApiKeyVerificationResultDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ApiKeyVerificationResultDto?)null);

        _remoteClient.VerifyApiKeyAsync("uk_bad", Arg.Any<CancellationToken>())
            .Returns(ApiKeyVerificationResultDto.Invalid);
        _remoteClient.VerifyApiKeyAsync("uk_err", Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Identity Center unreachable"));

        var sut = CreateSut();

        (await sut.ResolveAsync("uk_bad", ct)).ShouldBeNull();
        (await sut.ResolveAsync("uk_err", ct)).ShouldBeNull();
        (await sut.ResolveAsync("   ", ct)).ShouldBeNull();

        await _cacheManager.DidNotReceiveWithAnyArgs()
            .SetAsync(default!, default!, default, ct);
    }

    [Fact]
    public async Task ResolveAsync_ContinuesToCenterWhenCacheReadThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var keyId = Guid.NewGuid();

        _cacheManager.GetAsync<ApiKeyVerificationResultDto>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Redis blip"));
        _remoteClient.VerifyApiKeyAsync("sk_live", Arg.Any<CancellationToken>())
            .Returns(new ApiKeyVerificationResultDto(true, ApiKeyKind.System, keyId, null, "void-era", null));

        var sut = CreateSut();
        var identity = await sut.ResolveAsync("sk_live", ct);

        identity.ShouldNotBeNull();
        identity.KeyId.ShouldBe(keyId);
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
