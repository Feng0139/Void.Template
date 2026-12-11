namespace Void.Core.Options;

/// <summary>Cache / Redis configuration. Bound from the "Cache" section.</summary>
public sealed class CacheOptions
{
    public const int DefaultDeleteBatchSize = 500;

    /// <summary>Redis logical database index.</summary>
    public int RedisDatabaseIndex { get; init; } = 0;

    /// <summary>Maximum number of keys deleted per DEL round-trip in prefix removals.</summary>
    public int DeleteBatchSize { get; init; } = DefaultDeleteBatchSize;
}