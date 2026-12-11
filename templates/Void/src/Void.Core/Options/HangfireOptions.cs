namespace Void.Core.Options;

/// <summary>Hangfire background job system configuration. Bound from the "Hangfire" section.</summary>
public sealed class HangfireOptions
{
    /// <summary>
    /// Enables the Hangfire background job system (storage, server and scheduler).
    /// When false, no Hangfire services are registered at all.
    /// </summary>
    public bool Enable { get; init; } = true;

    /// <summary>Dashboard configuration. Requires <see cref="Enable"/> to be true.</summary>
    public HangfireDashboardOptions Dashboard { get; init; } = new();
}

/// <summary>Hangfire dashboard configuration. Bound from the "Hangfire:Dashboard" section.</summary>
public sealed class HangfireDashboardOptions
{
    /// <summary>Enables the Hangfire dashboard UI.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>Path where the dashboard is served. Defaults to "/hangfire".</summary>
    public string Path { get; init; } = "/hangfire";

/*#if (!IncludeRBAC)
    /// <summary>
    /// User names (matching <c>UserAccount.UserName</c>) allowed to open the dashboard when RBAC is disabled.
    /// Dashboard access is denied when this list is empty.
    /// </summary>
    public string[] AdminUserNames { get; init; } = [];

#endif*/
    /// <summary>Name of the cookie that carries the access token for browser dashboard access.</summary>
    public string CookieName { get; init; } = "hangfire_token";
}