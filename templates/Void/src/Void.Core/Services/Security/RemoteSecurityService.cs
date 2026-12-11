using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Void.Core.Caching;
using Void.Core.Options;
using Void.Message.Dto.Security;

namespace Void.Core.Services.Security;

/// <summary>
/// Evaluates endpoint authorization in remote business services (AuthMode=Remote) by fetching
/// per-user endpoint snapshots from the central Identity/RBAC service and caching them in Redis.
/// </summary>
public sealed class RemoteSecurityService(
    IRemoteSecurityClient remoteSecurityClient,
    ICacheManager cacheManager,
    IOptions<SecurityOptions> securityOptions,
    ILogger<RemoteSecurityService> logger)
    : IEndpointAuthorizationService
{
    public async Task<bool> VerifyPermissionEndpointAsync(
        Guid accountId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(method))
            return false;

        var serviceName = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);
        var cacheKey = BuildCacheKey(serviceName, accountId);
        var ttl = TimeSpan.FromSeconds(Math.Max(1, securityOptions.Value.CacheTtlSeconds));

        UserEndpointAccessSnapshotDto? snapshot;
        try
        {
            snapshot = await cacheManager.GetOrSetAsync(
                cacheKey,
                async ct => await remoteSecurityClient.GetUserEndpointSnapshotAsync(accountId, serviceName, ct)
                            ?? new UserEndpointAccessSnapshotDto(accountId, serviceName, false, []),
                ttl,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to fetch RBAC endpoint snapshot for account {AccountId} on service '{ServiceName}'. Denying access.",
                accountId,
                serviceName);
            return false;
        }

        if (snapshot is null)
            return false;

        if (snapshot.IsSuperAdmin)
            return true;

        if (snapshot.Endpoints.Count == 0)
            return false;

        var normalizedMethod = SecurityEndpointNormalizer.NormalizeMethod(method);
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(routeTemplate))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(routeTemplate));

        if (!string.IsNullOrWhiteSpace(requestPath))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(requestPath));

        if (candidates.Count == 0)
            return false;

        return snapshot.Endpoints.Any(item =>
            string.Equals(
                SecurityEndpointNormalizer.NormalizeMethod(item.Method),
                normalizedMethod,
                StringComparison.Ordinal)
            && candidates.Contains(SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint)));
    }

    public static string BuildCacheKey(string serviceName, Guid accountId)
    {
        return $"security:snapshot:{SecurityEndpointNormalizer.NormalizeServiceName(serviceName)}:{accountId:N}";
    }
}
