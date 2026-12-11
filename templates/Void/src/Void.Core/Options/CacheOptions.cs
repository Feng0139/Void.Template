namespace Void.Core.Options;

/// <summary>Cache / Redis configuration. Bound from the "Cache" section.</summary>
public sealed class CacheOptions
{
    public const int DefaultDeleteBatchSize = 500;

    /// <summary>Redis logical database index.</summary>
    public int RedisDatabaseIndex { get; init; } = 0;

    /// <summary>
    /// Optional namespace prefix automatically prepended to all Redis keys (e.g. <c>void_identity</c>),
    /// isolating multiple services sharing Redis database 0 (and staying compatible with Redis Cluster).
    /// </summary>
    public string KeyPrefix { get; init; } = string.Empty;

    /// <summary>Maximum number of keys deleted per DEL round-trip in prefix removals.</summary>
    public int DeleteBatchSize { get; init; } = DefaultDeleteBatchSize;

    /// <summary>Returns the normalized prefix ending with <c>:</c>, or empty string when unset.</summary>
    public string GetNormalizedKeyPrefix()
    {
        if (string.IsNullOrWhiteSpace(KeyPrefix))
            return string.Empty;

        var trimmed = KeyPrefix.Trim().TrimEnd(':');
        return string.IsNullOrEmpty(trimmed) ? string.Empty : $"{trimmed}:";
    }

    /// <summary>Applies <see cref="KeyPrefix"/> to <paramref name="key"/> without introducing duplicate colons.</summary>
    public string FormatKey(string key)
    {
        return FormatKey(GetNormalizedKeyPrefix(), key);
    }

    public static string FormatKey(string normalizedPrefix, string key)
    {
        if (string.IsNullOrEmpty(normalizedPrefix))
            return key;

        return normalizedPrefix + key.TrimStart(':');
    }
}
