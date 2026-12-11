namespace Void.Core.Caching.ApiKey;

/// <summary>Which API key table an activity record belongs to.</summary>
public enum ApiKeySource
{
    System = 1,
    User = 2
}

/// <summary>
/// Tracks "last used" activity for API keys without writing to the database
/// on every request. Activity is recorded cheaply (e.g. in Redis) and flushed back
/// to persistent storage periodically by a background job.
/// </summary>
public interface IApiKeyActivityTracker
{
    /// <summary>
    /// Records that the given API key was used at <paramref name="usedAt"/>.
    /// Intended to be cheap and non-blocking on the request hot path.
    /// </summary>
    Task TouchAsync(ApiKeySource source, Guid apiKeyId, DateTimeOffset usedAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns and clears all pending activity records for the given source
    /// (api key id -> last used time).
    /// </summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> TakePendingAsync(ApiKeySource source, CancellationToken cancellationToken = default);
}
