using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Void.Composition.Caching;
//#if (EnableApiKeyCenter)
using Void.Composition.Caching.ApiKey;
//#endif
using Void.Core.Caching;
//#if (EnableApiKeyCenter)
using Void.Core.Caching.ApiKey;
//#endif

namespace Void.Composition.Extensions;

public static class RedisExtensions
{
    public static IServiceCollection AddRedisCache(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var connectionString = configuration.GetConnectionString("Redis")
                ?? throw new InvalidOperationException(
                    "ConnectionStrings:Redis is not configured.");

            return ConnectionMultiplexer.Connect(connectionString);
        });

        services.AddSingleton<ICacheManager, RedisCacheManager>();
//#if (EnableApiKeyCenter)
        services.AddSingleton<IApiKeyActivityTracker, RedisApiKeyActivityTracker>();
//#endif

        return services;
    }
}