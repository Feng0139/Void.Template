using Microsoft.Extensions.Options;
using Void.Core.DependencyInjection;
using Void.Core.Options;

namespace Void.Core.Caching.Identity;

public interface ITokenRevocationStore
{
    /// <summary>
    /// Records a per-account revocation watermark so any access token issued at or before
    /// <paramref name="revokedAt"/> is immediately rejected on subsequent requests.
    /// </summary>
    Task RevokeUserTokensAsync(
        Guid accountId,
        DateTimeOffset? revokedAt = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns true if an access token for <paramref name="accountId"/> issued at
    /// <paramref name="issuedAtUnixMs"/> has been revoked by a later watermark.
    /// </summary>
    Task<bool> IsTokenRevokedAsync(
        Guid accountId,
        long issuedAtUnixMs,
        CancellationToken cancellationToken = default);
}

public sealed record TokenRevocationRecord(long RevokedAtUnixMs);

public sealed class TokenRevocationStore(
    ICacheManager cacheManager,
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider
//#if (EnableOAuthServer)
    , IOptions<OAuthOptions>? oauthOptions = null
//#endif
    )
    : ITokenRevocationStore, IScopedDependency
{
    public const string IssuedAtMillisecondsClaim = "auth_ts";

    private const string KeyPrefix = "auth:revoked_before:";

    public async Task RevokeUserTokensAsync(
        Guid accountId,
        DateTimeOffset? revokedAt = null,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty)
            return;

        var effectiveTime = revokedAt ?? timeProvider.GetUtcNow();
        var effectiveMs = effectiveTime.ToUnixTimeMilliseconds();
        var key = BuildKey(accountId);

        // Never move the revocation watermark backwards under concurrent revocations.
        var existing = await cacheManager.GetAsync<TokenRevocationRecord>(key, cancellationToken);
        if (existing is not null && existing.RevokedAtUnixMs > effectiveMs)
            effectiveMs = existing.RevokedAtUnixMs;

        var maxLifetimeMinutes = Math.Max(1, jwtOptions.Value.ExpireMinutes);
//#if (EnableOAuthServer)
        maxLifetimeMinutes = Math.Max(
            maxLifetimeMinutes,
            oauthOptions?.Value.Server.AccessTokenExpireMinutes ?? 0);
//#endif
        var ttl = TimeSpan.FromMinutes(maxLifetimeMinutes + 2);

        await cacheManager.SetAsync(key, new TokenRevocationRecord(effectiveMs), ttl, cancellationToken);
    }

    public async Task<bool> IsTokenRevokedAsync(
        Guid accountId,
        long issuedAtUnixMs,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty)
            return false;

        var record = await cacheManager.GetAsync<TokenRevocationRecord>(
            BuildKey(accountId), cancellationToken);

        return record is not null && issuedAtUnixMs <= record.RevokedAtUnixMs;
    }

    private static string BuildKey(Guid accountId) => $"{KeyPrefix}{accountId:N}";
}
