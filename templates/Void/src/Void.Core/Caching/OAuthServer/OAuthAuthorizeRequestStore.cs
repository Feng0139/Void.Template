using System.Security.Cryptography;
using Void.Core.DependencyInjection;

namespace Void.Core.Caching.OAuthServer;

public interface IOAuthAuthorizeRequestStore
{
    Task<OAuthAuthorizeRequest> CreateAsync(
        string clientId,
        string redirectUri,
        IReadOnlyList<string> scopes,
        string? state,
        string? codeChallenge,
        string? codeChallengeMethod,
        string? nonce,
        TimeSpan timeToLive,
        string? resource = null,
        CancellationToken cancellationToken = default);

    Task<OAuthAuthorizeRequest?> GetAsync(string requestId, CancellationToken cancellationToken = default);

    Task<OAuthAuthorizeRequest?> TakeAsync(string requestId, CancellationToken cancellationToken = default);
}

public sealed class OAuthAuthorizeRequestStore(ICacheManager cacheManager, TimeProvider timeProvider)
    : IOAuthAuthorizeRequestStore, IScopedDependency
{
    private const string KeyPrefix = "oauth:server:req:";
    private const int RequestIdByteLength = 32;

    public async Task<OAuthAuthorizeRequest> CreateAsync(
        string clientId,
        string redirectUri,
        IReadOnlyList<string> scopes,
        string? state,
        string? codeChallenge,
        string? codeChallengeMethod,
        string? nonce,
        TimeSpan timeToLive,
        string? resource = null,
        CancellationToken cancellationToken = default)
    {
        if (timeToLive <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeToLive));

        var requestId = Convert.ToBase64String(RandomNumberGenerator.GetBytes(RequestIdByteLength))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        var issuedAt = timeProvider.GetUtcNow();
        var record = new OAuthAuthorizeRequest(
            requestId,
            clientId,
            redirectUri,
            scopes,
            state,
            codeChallenge,
            codeChallengeMethod,
            nonce,
            issuedAt,
            issuedAt.Add(timeToLive),
            resource);

        await cacheManager.SetAsync($"{KeyPrefix}{requestId}", record, timeToLive, cancellationToken);

        return record;
    }

    public Task<OAuthAuthorizeRequest?> GetAsync(string requestId, CancellationToken cancellationToken = default)
    {
        return cacheManager.GetAsync<OAuthAuthorizeRequest>($"{KeyPrefix}{requestId}", cancellationToken);
    }

    public Task<OAuthAuthorizeRequest?> TakeAsync(string requestId, CancellationToken cancellationToken = default)
    {
        return cacheManager.TakeAsync<OAuthAuthorizeRequest>($"{KeyPrefix}{requestId}", cancellationToken);
    }
}
