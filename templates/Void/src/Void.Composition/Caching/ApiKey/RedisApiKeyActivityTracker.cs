using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Void.Core.Caching.ApiKey;
using Void.Core.Options;

namespace Void.Composition.Caching.ApiKey;

/// <summary>
/// Redis-backed implementation of <see cref="IApiKeyActivityTracker"/>.
/// Each source (system/user) keeps its own hash (field = api key id, value = unix ms),
/// so recording is monotonic and flushing is one atomic read-and-clear.
/// </summary>
public sealed class RedisApiKeyActivityTracker(
    IConnectionMultiplexer connectionMultiplexer,
    IOptions<CacheOptions> options)
    : IApiKeyActivityTracker
{
    private const string KeyPrefix = "apikey:activity:";

    // Only advance the stored timestamp so out-of-order writes or failure restores never move backwards.
    private const string TouchScript = """
        local current = redis.call('HGET', KEYS[1], ARGV[1])
        if (not current) or (tonumber(ARGV[2]) > tonumber(current)) then
            redis.call('HSET', KEYS[1], ARGV[1], ARGV[2])
        end
        return 1
        """;

    // Atomically HGETALL then DEL to avoid losing records between read and clear.
    private const string TakeScript = """
        local data = redis.call('HGETALL', KEYS[1])
        redis.call('DEL', KEYS[1])
        return data
        """;

    private readonly IDatabase _database = connectionMultiplexer.GetDatabase(options.Value.RedisDatabaseIndex);
    private readonly string _namespacePrefix = options.Value.GetNormalizedKeyPrefix();

    public Task TouchAsync(ApiKeySource source, Guid apiKeyId, DateTimeOffset usedAt, CancellationToken cancellationToken = default)
    {
        return _database
            .ScriptEvaluateAsync(
                TouchScript,
                [new RedisKey(KeyFor(source))],
                [apiKeyId.ToString("N"), usedAt.ToUnixTimeMilliseconds()])
            .WaitAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> TakePendingAsync(
        ApiKeySource source,
        CancellationToken cancellationToken = default)
    {
        var result = await _database
            .ScriptEvaluateAsync(TakeScript, [new RedisKey(KeyFor(source))])
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        var resultArray = (RedisResult[]?)result ?? [];
        var entries = new Dictionary<Guid, DateTimeOffset>(resultArray.Length / 2);

        for (var i = 0; i + 1 < resultArray.Length; i += 2)
        {
            if (!Guid.TryParse((string?)resultArray[i], out var apiKeyId))
                continue;

            var unixMs = (long)resultArray[i + 1];
            entries[apiKeyId] = DateTimeOffset.FromUnixTimeMilliseconds(unixMs);
        }

        return entries;
    }

    private string KeyFor(ApiKeySource source) =>
        CacheOptions.FormatKey(_namespacePrefix, KeyPrefix + (source == ApiKeySource.System ? "system" : "user"));
}
