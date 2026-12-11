using System.Security.Cryptography;
using Void.Message.Enum.Identity;
using Void.Core.DependencyInjection;

namespace Void.Core.Caching.OAuth;

public sealed class OAuthStateStore(
    ICacheManager cacheManager,
    TimeProvider timeProvider)
    : IOAuthStateStore, IScopedDependency
{
    private const string KeyPrefix = "oauth:state:";
    private const int StateByteLength = 32;

    public async Task<OAuthState> CreateAsync(
        string provider,
        OAuthFlow flow,
        Guid? accountId,
        string codeVerifier,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default)
    {
        if (timeToLive <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeToLive));

        var state = Convert.ToBase64String(RandomNumberGenerator.GetBytes(StateByteLength))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var issuedAt = timeProvider.GetUtcNow();
        var record = new OAuthState(
            state,
            provider,
            flow,
            accountId,
            codeVerifier,
            issuedAt,
            issuedAt.Add(timeToLive));

        await cacheManager.SetAsync(
            $"{KeyPrefix}{state}",
            record,
            timeToLive,
            cancellationToken);

        return record;
    }

    public Task<OAuthState?> TakeAsync(
        string state,
        CancellationToken cancellationToken = default)
    {
        return cacheManager.TakeAsync<OAuthState>(
            $"{KeyPrefix}{state}",
            cancellationToken);
    }
}
