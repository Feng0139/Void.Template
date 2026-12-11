using System.Security.Cryptography;
using Void.Core.Cryptography.Encryption;
using Void.Core.DependencyInjection;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuth;

namespace Void.Core.Caching.OAuth;

public sealed class OAuthRegistrationStore(
    ICacheManager cacheManager,
    ISecretEncryptor secretEncryptor,
    TimeProvider timeProvider)
    : IOAuthRegistrationStore, IScopedDependency
{
    private const string KeyPrefix = "oauth:registration:";
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(10);

    public async Task<string> CreateAsync(
        OAuthUserInfo userInfo,
        CancellationToken cancellationToken = default)
    {
        var code = CreateCode();
        var expiresAt = timeProvider.GetUtcNow().Add(TimeToLive);
        var token = userInfo.Token;

        var encryptedAccessToken = !string.IsNullOrWhiteSpace(token?.AccessToken)
            ? secretEncryptor.Encrypt(token.AccessToken, OAuthTokenPurposes.AccessToken)
            : null;
        var encryptedRefreshToken = !string.IsNullOrWhiteSpace(token?.RefreshToken)
            ? secretEncryptor.Encrypt(token.RefreshToken, OAuthTokenPurposes.RefreshToken)
            : null;

        var registration = new OAuthRegistration(
            code,
            userInfo.Provider,
            userInfo.ProviderUserId,
            userInfo.UserName,
            userInfo.Email,
            userInfo.DisplayName,
            expiresAt,
            encryptedAccessToken,
            token?.AccessTokenExpiresAt,
            encryptedRefreshToken,
            token?.RefreshTokenExpiresAt,
            token?.Scope,
            token?.ExtraData);

        await cacheManager.SetAsync(
            $"{KeyPrefix}{code}",
            registration,
            TimeToLive,
            cancellationToken);

        return code;
    }

    public Task<OAuthRegistration?> TakeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        return cacheManager.TakeAsync<OAuthRegistration>(
            $"{KeyPrefix}{code}",
            cancellationToken);
    }

    public Task RestoreAsync(
        OAuthRegistration registration,
        CancellationToken cancellationToken = default)
    {
        var remaining = registration.ExpiresAt - timeProvider.GetUtcNow();
        if (remaining <= TimeSpan.Zero)
            return Task.CompletedTask;

        return cacheManager.SetAsync(
            $"{KeyPrefix}{registration.Code}",
            registration,
            remaining,
            cancellationToken);
    }

    private static string CreateCode()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
