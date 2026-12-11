namespace Void.Core.Options;

/// <summary>
/// RBAC security configuration shared by the central RBAC service (AuthMode=Local)
/// and remote business services (AuthMode=Remote).
/// </summary>
public sealed class SecurityOptions
{
    /// <summary>
    /// Logical service identifier used to scope RBAC endpoint discovery and authorization
    /// across microservices (e.g. "identity", "order-service").
    /// </summary>
    public string ServiceName { get; init; } = "default";

    /// <summary>
    /// Remote RBAC client only: base URL of the central Identity/RBAC service
    /// (e.g. "https://auth.example.com").
    /// </summary>
    public string CenterBaseUrl { get; init; } = string.Empty;

    /// <summary>
    /// Remote RBAC client only: System API Key issued by the Identity Center
    /// for authenticating internal RBAC calls (endpoint registration and snapshot queries).
    /// </summary>
    public string CenterApiKey { get; init; } = string.Empty;

    /// <summary>
    /// Remote RBAC client only: duration in seconds to cache per-user endpoint authorization snapshots.
    /// </summary>
    public int CacheTtlSeconds { get; init; } = 30;
}
