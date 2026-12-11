using System.Security.Cryptography;
using Void.Core.DependencyInjection;

namespace Void.Core.Caching.OAuthServer;

public interface IOAuthAuthorizationCodeStore
{
    string GenerateCode();

    Task StoreAsync(OAuthAuthorizationCode record, TimeSpan timeToLive, CancellationToken cancellationToken = default);

    Task<OAuthAuthorizationCode?> TakeAsync(string code, CancellationToken cancellationToken = default);
}

public sealed class OAuthAuthorizationCodeStore(ICacheManager cacheManager)
    : IOAuthAuthorizationCodeStore, IScopedDependency
{
    private const string KeyPrefix = "oauth:server:code:";
    private const int CodeByteLength = 32;

    public string GenerateCode()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(CodeByteLength))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public Task StoreAsync(OAuthAuthorizationCode record, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
        if (timeToLive <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeToLive));

        return cacheManager.SetAsync($"{KeyPrefix}{record.Code}", record, timeToLive, cancellationToken);
    }

    public Task<OAuthAuthorizationCode?> TakeAsync(string code, CancellationToken cancellationToken = default)
    {
        return cacheManager.TakeAsync<OAuthAuthorizationCode>($"{KeyPrefix}{code}", cancellationToken);
    }
}
