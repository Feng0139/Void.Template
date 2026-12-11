using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Void.Core.Caching;
using Void.Core.Options;
using Void.Core.Services.ApiKey;
using Void.Message.Dto.ApiKey;

namespace Void.Api.Authentication.ApiKey;

/// <summary>
/// Resolves incoming API keys in remote business services (AuthMode=Remote) by calling the
/// central Identity service and caching valid verification results in Redis keyed by SHA-256 hash.
/// Fails closed on remote errors and never caches invalid keys.
/// </summary>
public sealed class RemoteApiKeyService(
    IRemoteApiKeyClient remoteApiKeyClient,
    ICacheManager cacheManager,
    IOptions<ApiKeyOptions> apiKeyOptions,
    TimeProvider timeProvider,
    ILogger<RemoteApiKeyService> logger)
    : IApiKeyService
{
    public async Task<ApiKeyIdentity?> ResolveAsync(string apiKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var now = timeProvider.GetUtcNow();
        var cacheKey = BuildCacheKey(apiKey);

        ApiKeyVerificationResultDto? cached = null;
        try
        {
            cached = await cacheManager.GetAsync<ApiKeyVerificationResultDto>(cacheKey, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to read remote API key cache; falling back to Identity Center verification.");
        }

        if (TryToIdentity(cached, now, out var cachedIdentity))
            return cachedIdentity;

        ApiKeyVerificationResultDto? verified;
        try
        {
            verified = await remoteApiKeyClient.VerifyApiKeyAsync(apiKey, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to verify API key with Identity Center. Denying authentication.");
            return null;
        }

        if (!TryToIdentity(verified, now, out var identity) || verified is null)
            return null;

        var maxTtl = TimeSpan.FromSeconds(Math.Max(1, apiKeyOptions.Value.CacheTtlSeconds));
        var effectiveTtl = verified.ExpiresAt is { } expiresAt
            ? (expiresAt - now < maxTtl ? expiresAt - now : maxTtl)
            : maxTtl;

        if (effectiveTtl > TimeSpan.Zero)
        {
            try
            {
                await cacheManager.SetAsync(cacheKey, verified, effectiveTtl, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to cache verified remote API key identity.");
            }
        }

        return identity;
    }

    public static string BuildCacheKey(string apiKey)
    {
        var hashHex = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
        return $"apikey:verify:{hashHex}";
    }

    private static bool TryToIdentity(
        ApiKeyVerificationResultDto? result,
        DateTimeOffset now,
        out ApiKeyIdentity? identity)
    {
        identity = null;

        if (result is null
            || !result.IsValid
            || result.Kind is null
            || result.KeyId is null
            || result.KeyId == Guid.Empty
            || string.IsNullOrWhiteSpace(result.Name))
        {
            return false;
        }

        if (result.ExpiresAt is { } expiresAt && expiresAt <= now)
            return false;

        if (result.Kind == Void.Message.Enum.ApiKey.ApiKeyKind.User
            && (result.AccountId is null || result.AccountId == Guid.Empty))
        {
            return false;
        }

        identity = new ApiKeyIdentity(
            result.Kind.Value,
            result.KeyId.Value,
            result.AccountId,
            result.Name);

        return true;
    }
}
