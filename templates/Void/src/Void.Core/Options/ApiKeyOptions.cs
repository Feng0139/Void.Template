namespace Void.Core.Options;

/// <summary>API Key configuration. Bound from the "ApiKey" section.</summary>
public sealed class ApiKeyOptions
{
//#if (EnableApiKeyCenter)
    /// <summary>
    /// Permanently delete revoked or expired API keys after this many days (0 disables automatic cleanup).
    /// </summary>
    public int InactiveKeyRetentionDays { get; init; } = 30;
//#endif
//#if (EnableApiKeyClient)
    /// <summary>
    /// Base URL of the central Identity service hosting <c>POST /api/api-keys/internal/verify</c>
    /// (e.g. "https://auth.example.com").
    /// </summary>
    public string CenterBaseUrl { get; init; } = string.Empty;

    /// <summary>
    /// System API Key issued by the Identity Center for authenticating internal API key
    /// verification requests.
    /// </summary>
    public string CenterApiKey { get; init; } = string.Empty;

    /// <summary>
    /// Maximum duration in seconds to cache valid API key verification results in Redis.
    /// Effective TTL is clamped to the key's <c>ExpiresAt</c> when present.
    /// </summary>
    public int CacheTtlSeconds { get; init; } = 30;
//#endif
}
