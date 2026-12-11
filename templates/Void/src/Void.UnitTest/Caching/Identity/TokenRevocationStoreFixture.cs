using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Void.Core.Caching;
using Void.Core.Caching.Identity;
using Void.Core.Options;

namespace Void.UnitTest.Caching.Identity;

public sealed class TokenRevocationStoreFixture : UnitTestBase
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 7, 30, 0, 500, TimeSpan.Zero);

    private readonly ICacheManager _cacheManager = SubstituteFor<ICacheManager>();
    private readonly Dictionary<string, TokenRevocationRecord> _backing = [];
    private readonly Dictionary<string, TimeSpan?> _expiries = [];
    private readonly TokenRevocationStore _store;

    public TokenRevocationStoreFixture()
    {
        _cacheManager.GetAsync<TokenRevocationRecord>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_backing.GetValueOrDefault(call.Arg<string>())));

        _cacheManager.SetAsync(Arg.Any<string>(), Arg.Any<object>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var key = call.Arg<string>();
                _backing[key] = (TokenRevocationRecord)call.Arg<object>();
                _expiries[key] = call.Arg<TimeSpan?>();
                return Task.CompletedTask;
            });

        _store = new TokenRevocationStore(
            _cacheManager,
            Options.Create(new JwtOptions { ExpireMinutes = 60 }),
            new FixedTimeProvider(FixedNow)
//#if (EnableOAuthServer)
            , Options.Create(new OAuthOptions { Server = new OAuthServerOptions { AccessTokenExpireMinutes = 90 } })
//#endif
            );
    }

    [Fact]
    public async Task RevokeUserTokensAsync_RejectsOlderAndEqualTokens_AllowsNewerSameSecondTokens()
    {
        var accountId = Guid.NewGuid();
        var issuedBeforeMs = FixedNow.AddMilliseconds(-200).ToUnixTimeMilliseconds();
        var issuedAtExactMs = FixedNow.ToUnixTimeMilliseconds();
        var issuedAfterSameSecondMs = FixedNow.AddMilliseconds(100).ToUnixTimeMilliseconds();

        (await _store.IsTokenRevokedAsync(accountId, issuedBeforeMs, TestContext.Current.CancellationToken))
            .ShouldBeFalse();

        await _store.RevokeUserTokensAsync(accountId, cancellationToken: TestContext.Current.CancellationToken);

        (await _store.IsTokenRevokedAsync(accountId, issuedBeforeMs, TestContext.Current.CancellationToken))
            .ShouldBeTrue();
        (await _store.IsTokenRevokedAsync(accountId, issuedAtExactMs, TestContext.Current.CancellationToken))
            .ShouldBeTrue();
        (await _store.IsTokenRevokedAsync(accountId, issuedAfterSameSecondMs, TestContext.Current.CancellationToken))
            .ShouldBeFalse();

//#if (EnableOAuthServer)
        _expiries.Values.ShouldHaveSingleItem().ShouldBe(TimeSpan.FromMinutes(92));
//#endif
/*#if (!EnableOAuthServer)
        _expiries.Values.ShouldHaveSingleItem().ShouldBe(TimeSpan.FromMinutes(62));
#endif*/
    }

    [Fact]
    public async Task RevokeUserTokensAsync_NeverMovesWatermarkBackwards()
    {
        var accountId = Guid.NewGuid();
        var later = FixedNow.AddSeconds(10);
        var earlier = FixedNow.AddSeconds(-10);

        await _store.RevokeUserTokensAsync(accountId, later, TestContext.Current.CancellationToken);
        await _store.RevokeUserTokensAsync(accountId, earlier, TestContext.Current.CancellationToken);

        (await _store.IsTokenRevokedAsync(accountId, FixedNow.ToUnixTimeMilliseconds(), TestContext.Current.CancellationToken))
            .ShouldBeTrue();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
