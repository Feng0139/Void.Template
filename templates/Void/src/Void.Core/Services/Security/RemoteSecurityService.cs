using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Void.Core.Caching;
using Void.Core.Options;
using Void.Message.Dto.Security;

namespace Void.Core.Services.Security;

/// <summary>
/// Evaluates endpoint authorization in remote business services (AuthMode=Remote) by fetching
/// per-user and per-system-API-key endpoint snapshots from the central Identity/RBAC service
/// and caching them in Redis.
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

        var snapshot = await GetUserSnapshotAsync(accountId, cancellationToken);
        if (snapshot is null)
            return false;

        if (snapshot.IsSuperAdmin)
            return true;

        return MatchesAnyEndpoint(snapshot.Endpoints, routeTemplate, requestPath, method);
    }

    public async Task<bool> VerifySystemApiKeyEndpointAsync(
        Guid systemApiKeyId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default)
    {
        if (systemApiKeyId == Guid.Empty || string.IsNullOrWhiteSpace(method))
            return false;

        var snapshot = await GetSystemApiKeySnapshotAsync(systemApiKeyId, cancellationToken);
        if (snapshot is null)
            return false;

        return MatchesAnyEndpoint(snapshot.Endpoints, routeTemplate, requestPath, method);
    }

    public async Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        Guid accountId,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty || candidates.Count == 0)
            return new HashSet<EndpointAccessItem>();

        var normalizedCandidates = NormalizeCandidates(candidates);
        if (normalizedCandidates.Count == 0)
            return new HashSet<EndpointAccessItem>();

        var snapshot = await GetUserSnapshotAsync(accountId, cancellationToken);
        if (snapshot is null)
            return new HashSet<EndpointAccessItem>();

        if (snapshot.IsSuperAdmin)
            return normalizedCandidates;

        return IntersectEndpoints(snapshot.Endpoints, normalizedCandidates);
    }

    public async Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedSystemApiKeyEndpointsAsync(
        Guid systemApiKeyId,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken = default)
    {
        if (systemApiKeyId == Guid.Empty || candidates.Count == 0)
            return new HashSet<EndpointAccessItem>();

        var normalizedCandidates = NormalizeCandidates(candidates);
        if (normalizedCandidates.Count == 0)
            return new HashSet<EndpointAccessItem>();

        var snapshot = await GetSystemApiKeySnapshotAsync(systemApiKeyId, cancellationToken);
        if (snapshot is null)
            return new HashSet<EndpointAccessItem>();

        return IntersectEndpoints(snapshot.Endpoints, normalizedCandidates);
    }

    public static string BuildCacheKey(string serviceName, Guid accountId)
    {
        return $"security:snapshot:{SecurityEndpointNormalizer.NormalizeServiceName(serviceName)}:{accountId:N}";
    }

    public static string BuildSystemApiKeyCacheKey(string serviceName, Guid systemApiKeyId)
    {
        return $"security:system-key-snapshot:{SecurityEndpointNormalizer.NormalizeServiceName(serviceName)}:{systemApiKeyId:N}";
    }

    private async Task<UserEndpointAccessSnapshotDto?> GetUserSnapshotAsync(
        Guid accountId, CancellationToken cancellationToken)
    {
        var serviceName = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);
        var cacheKey = BuildCacheKey(serviceName, accountId);
        var ttl = TimeSpan.FromSeconds(Math.Max(1, securityOptions.Value.CacheTtlSeconds));

        try
        {
            return await cacheManager.GetOrSetAsync(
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
            return null;
        }
    }

    private async Task<SystemApiKeyEndpointAccessSnapshotDto?> GetSystemApiKeySnapshotAsync(
        Guid systemApiKeyId, CancellationToken cancellationToken)
    {
        var serviceName = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);
        var cacheKey = BuildSystemApiKeyCacheKey(serviceName, systemApiKeyId);
        var ttl = TimeSpan.FromSeconds(Math.Max(1, securityOptions.Value.CacheTtlSeconds));

        try
        {
            return await cacheManager.GetOrSetAsync(
                cacheKey,
                async ct => await remoteSecurityClient.GetSystemApiKeyEndpointSnapshotAsync(systemApiKeyId, serviceName, ct)
                            ?? new SystemApiKeyEndpointAccessSnapshotDto(systemApiKeyId, serviceName, []),
                ttl,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Failed to fetch RBAC endpoint snapshot for system API key {SystemApiKeyId} on service '{ServiceName}'. Denying access.",
                systemApiKeyId,
                serviceName);
            return null;
        }
    }

    private static bool MatchesAnyEndpoint(
        IReadOnlyList<EndpointAccessItem> allowedEndpoints,
        string? routeTemplate,
        string requestPath,
        string method)
    {
        if (allowedEndpoints.Count == 0)
            return false;

        var normalizedMethod = SecurityEndpointNormalizer.NormalizeMethod(method);
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(routeTemplate))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(routeTemplate));

        if (!string.IsNullOrWhiteSpace(requestPath))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(requestPath));

        if (candidates.Count == 0)
            return false;

        return allowedEndpoints.Any(item =>
            string.Equals(
                SecurityEndpointNormalizer.NormalizeMethod(item.Method),
                normalizedMethod,
                StringComparison.Ordinal)
            && candidates.Contains(SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint)));
    }

    private static HashSet<EndpointAccessItem> NormalizeCandidates(IReadOnlyCollection<EndpointAccessItem> candidates)
    {
        var result = new HashSet<EndpointAccessItem>();
        foreach (var item in candidates)
        {
            if (string.IsNullOrWhiteSpace(item.Endpoint) || string.IsNullOrWhiteSpace(item.Method))
                continue;

            result.Add(new EndpointAccessItem(
                SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method)));
        }

        return result;
    }

    private static HashSet<EndpointAccessItem> IntersectEndpoints(
        IReadOnlyList<EndpointAccessItem> allowedEndpoints,
        HashSet<EndpointAccessItem> normalizedCandidates)
    {
        var authorized = new HashSet<EndpointAccessItem>();
        if (allowedEndpoints.Count == 0 || normalizedCandidates.Count == 0)
            return authorized;

        foreach (var item in allowedEndpoints)
        {
            var normalized = new EndpointAccessItem(
                SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method));

            if (normalizedCandidates.Contains(normalized))
                authorized.Add(normalized);
        }

        return authorized;
    }
}
