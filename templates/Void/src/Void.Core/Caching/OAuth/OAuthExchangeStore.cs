using System.Security.Cryptography;
using Void.Message.Dto.Account;
using Void.Core.DependencyInjection;

namespace Void.Core.Caching.OAuth;

public sealed class OAuthExchangeStore(
    ICacheManager cacheManager,
    TimeProvider timeProvider)
    : IOAuthExchangeStore, IScopedDependency
{
    private const string KeyPrefix = "oauth:exchange:";
    private static readonly TimeSpan TimeToLive = TimeSpan.FromMinutes(5);

    public string GenerateCode() => CreateCode();

    public Task StoreAsync(
        string code,
        AuthTokenDto token,
        CancellationToken cancellationToken = default)
    {
        var exchange = new OAuthExchange(
            code,
            token,
            timeProvider.GetUtcNow().Add(TimeToLive));

        return cacheManager.SetAsync(
            $"{KeyPrefix}{code}",
            exchange,
            TimeToLive,
            cancellationToken);
    }

    public async Task<string> CreateAsync(
        AuthTokenDto token,
        CancellationToken cancellationToken = default)
    {
        var code = CreateCode();
        await StoreAsync(code, token, cancellationToken);
        return code;
    }

    public async Task<AuthTokenDto?> TakeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        var exchange = await cacheManager.TakeAsync<OAuthExchange>(
            $"{KeyPrefix}{code}",
            cancellationToken);

        return exchange?.Token;
    }

    private static string CreateCode()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
