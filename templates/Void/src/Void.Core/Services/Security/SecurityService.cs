using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Void.Core.DependencyInjection;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Identity;
using Void.Message.Constants.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;

namespace Void.Core.Services.Security;

public interface ISecurityService : IEndpointAuthorizationService
{
    Task<CurrentUserPermissionsDto> GetCurrentUserPermissionsAsync(CancellationToken cancellationToken = default);

    Task<UserEndpointAccessSnapshotDto> GetUserEndpointSnapshotAsync(
        Guid accountId,
        string serviceName,
        CancellationToken cancellationToken = default);
}

public sealed class SecurityService(
    IRepository<UserRole> userRoleRepository,
    IRepository<Role> roleRepository,
    IRepository<RolePermission> rolePermissionRepository,
    IRepository<Permission> permissionRepository,
    IRepository<PermissionMenu> permissionMenuRepository,
    IRepository<Menu> menuRepository,
    IRepository<PermissionEndpoint> permissionEndpointRepository,
    ICurrentUser currentUser,
    IOptions<SecurityOptions> securityOptions,
    TimeProvider timeProvider)
    : ISecurityService, IEndpointAuthorizationService, IScopedDependency
{
    public Task<CurrentUserPermissionsDto> GetCurrentUserPermissionsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetUserSecurityContextAsync(currentUser.Id.GetValueOrDefault(), includeMenus: true, cancellationToken);
    }

    public async Task<UserEndpointAccessSnapshotDto> GetUserEndpointSnapshotAsync(
        Guid accountId,
        string serviceName,
        CancellationToken cancellationToken = default)
    {
        var normalizedService = SecurityEndpointNormalizer.NormalizeServiceName(
            serviceName, securityOptions.Value.ServiceName);

        if (accountId == Guid.Empty)
            return new UserEndpointAccessSnapshotDto(accountId, normalizedService, false, []);

        var now = timeProvider.GetUtcNow();
        var activeRoleIds = await GetActiveEnabledRoleIdsAsync(accountId, now, cancellationToken);
        if (activeRoleIds.Count == 0)
            return new UserEndpointAccessSnapshotDto(accountId, normalizedService, false, []);

        if (activeRoleIds.Contains(RoleConstants.SuperAdminId))
            return new UserEndpointAccessSnapshotDto(accountId, normalizedService, true, []);

        var enabledPermissionIds = await GetEnabledPermissionIdsAsync(activeRoleIds, cancellationToken);
        if (enabledPermissionIds.Count == 0)
            return new UserEndpointAccessSnapshotDto(accountId, normalizedService, false, []);

        var endpoints = await permissionEndpointRepository
            .QueryNoTracking()
            .Where(item => enabledPermissionIds.Contains(item.PermissionId)
                           && item.ServiceName.ToLower() == normalizedService)
            .Select(item => new { item.Endpoint, item.Method })
            .ToListAsync(cancellationToken);

        var normalizedEndpoints = endpoints
            .Select(item => new EndpointAccessItem(
                SecurityEndpointNormalizer.NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method)))
            .Distinct()
            .OrderBy(item => item.Endpoint, StringComparer.Ordinal)
            .ThenBy(item => item.Method, StringComparer.Ordinal)
            .ToArray();

        return new UserEndpointAccessSnapshotDto(accountId, normalizedService, false, normalizedEndpoints);
    }

    public async Task<bool> VerifyPermissionEndpointAsync(
        Guid accountId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(method))
            return false;

        var now = timeProvider.GetUtcNow();
        var activeRoleIds = await GetActiveEnabledRoleIdsAsync(accountId, now, cancellationToken);
        if (activeRoleIds.Count == 0)
            return false;

        if (activeRoleIds.Contains(RoleConstants.SuperAdminId))
            return true;

        var enabledPermissionIds = await GetEnabledPermissionIdsAsync(activeRoleIds, cancellationToken);
        if (enabledPermissionIds.Count == 0)
            return false;

        var normalizedService = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);
        var normalizedMethod = SecurityEndpointNormalizer.NormalizeMethod(method);
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(routeTemplate))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(routeTemplate));

        if (!string.IsNullOrWhiteSpace(requestPath))
            candidates.Add(SecurityEndpointNormalizer.NormalizeEndpoint(requestPath));

        if (candidates.Count == 0)
            return false;

        var candidateArray = candidates.ToArray();
        return await permissionEndpointRepository.AnyAsync(
            item => enabledPermissionIds.Contains(item.PermissionId)
                    && item.ServiceName.ToLower() == normalizedService
                    && item.Method.ToUpper() == normalizedMethod
                    && candidateArray.Contains(item.Endpoint.ToLower()),
            cancellationToken);
    }

    private async Task<CurrentUserPermissionsDto> GetUserSecurityContextAsync(
        Guid accountId, bool includeMenus, CancellationToken cancellationToken)
    {
        if (accountId == Guid.Empty)
            return new CurrentUserPermissionsDto([], [], []);

        var now = timeProvider.GetUtcNow();
        var userRoles = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId && (item.Deadline == null || item.Deadline > now))
            .ToListAsync(cancellationToken);

        if (userRoles.Count == 0)
            return new CurrentUserPermissionsDto([], [], []);

        var assignedRoleIds = userRoles.Select(item => item.RoleId).Distinct().ToArray();
        var enabledRoles = await roleRepository
            .QueryNoTracking()
            .Where(item => assignedRoleIds.Contains(item.Id) && item.Status == SecurityStatus.Enabled)
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        if (enabledRoles.Count == 0)
            return new CurrentUserPermissionsDto([], [], []);

        var enabledRoleSet = enabledRoles.Select(item => item.Id).ToHashSet();
        var roleDeadlines = new Dictionary<Guid, DateTimeOffset?>();
        foreach (var userRole in userRoles.Where(item => enabledRoleSet.Contains(item.RoleId)))
        {
            roleDeadlines[userRole.RoleId] = roleDeadlines.TryGetValue(userRole.RoleId, out var current)
                ? MergeDeadline(current, userRole.Deadline)
                : userRole.Deadline;
        }

        var authorizedRoles = enabledRoles
            .Select(item => new AuthorizedRoleDto(
                item.Id,
                item.Code,
                item.Name,
                item.Description,
                roleDeadlines[item.Id]))
            .ToArray();

        var activeRoleIds = roleDeadlines.Keys.ToArray();
        var isSuperAdmin = roleDeadlines.TryGetValue(RoleConstants.SuperAdminId, out var superAdminDeadline);

        var rolePermissionLinks = await rolePermissionRepository
            .QueryNoTracking()
            .Where(item => activeRoleIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);

        var linkedPermissionIds = rolePermissionLinks.Select(item => item.PermissionId).Distinct().ToArray();
        var linkedPermissions = linkedPermissionIds.Length == 0
            ? []
            : await permissionRepository
                .QueryNoTracking()
                .Where(item => linkedPermissionIds.Contains(item.Id) && item.Status == SecurityStatus.Enabled)
                .OrderBy(item => item.Sequence)
                .ThenBy(item => item.CreatedAt)
                .ToListAsync(cancellationToken);

        var roleIdsByPermission = rolePermissionLinks
            .GroupBy(item => item.PermissionId)
            .ToDictionary(group => group.Key, group => group.Select(item => item.RoleId).ToArray());

        var permissionMap = new Dictionary<Guid, AuthorizedPermissionDto>();
        foreach (var permission in linkedPermissions)
        {
            if (!roleIdsByPermission.TryGetValue(permission.Id, out var permRoleIds))
                continue;

            var deadline = AggregateDeadline(permRoleIds.Select(roleId => roleDeadlines[roleId]));
            permissionMap[permission.Id] = new AuthorizedPermissionDto(
                permission.Id,
                permission.Code,
                permission.Name,
                permission.Description,
                deadline);
        }

        if (isSuperAdmin)
        {
            var allEnabledPermissions = await permissionRepository
                .QueryNoTracking()
                .Where(item => item.Status == SecurityStatus.Enabled)
                .OrderBy(item => item.Sequence)
                .ThenBy(item => item.CreatedAt)
                .ToListAsync(cancellationToken);

            foreach (var permission in allEnabledPermissions)
            {
                var deadline = permissionMap.TryGetValue(permission.Id, out var existing)
                    ? MergeDeadline(existing.Deadline, superAdminDeadline)
                    : superAdminDeadline;

                permissionMap[permission.Id] = new AuthorizedPermissionDto(
                    permission.Id,
                    permission.Code,
                    permission.Name,
                    permission.Description,
                    deadline);
            }
        }

        var authorizedPermissions = permissionMap.Values.ToArray();
        if (!includeMenus)
            return new CurrentUserPermissionsDto(authorizedRoles, authorizedPermissions, []);

        var menuMap = new Dictionary<Guid, AuthorizedMenuDto>();
        if (permissionMap.Count > 0)
        {
            var permissionIds = permissionMap.Keys.ToArray();
            var permissionMenuLinks = await permissionMenuRepository
                .QueryNoTracking()
                .Where(item => permissionIds.Contains(item.PermissionId))
                .ToListAsync(cancellationToken);

            var linkedMenuIds = permissionMenuLinks.Select(item => item.MenuId).Distinct().ToArray();
            var linkedMenus = linkedMenuIds.Length == 0
                ? []
                : await menuRepository
                    .QueryNoTracking()
                    .Where(item => linkedMenuIds.Contains(item.Id) && item.Status == SecurityStatus.Enabled)
                    .OrderBy(item => item.Sequence)
                    .ThenBy(item => item.CreatedAt)
                    .ToListAsync(cancellationToken);

            var permissionIdsByMenu = permissionMenuLinks
                .GroupBy(item => item.MenuId)
                .ToDictionary(group => group.Key, group => group.Select(item => item.PermissionId).ToArray());

            foreach (var menu in linkedMenus)
            {
                if (!permissionIdsByMenu.TryGetValue(menu.Id, out var menuPermIds))
                    continue;

                var deadline = AggregateDeadline(menuPermIds.Select(pid => permissionMap[pid].Deadline));
                menuMap[menu.Id] = new AuthorizedMenuDto(
                    menu.Id,
                    menu.ParentId,
                    menu.Type,
                    menu.Name,
                    menu.Description,
                    menu.Path,
                    menu.Icon,
                    menu.Sequence,
                    deadline);
            }
        }

        if (isSuperAdmin)
        {
            var allEnabledMenus = await menuRepository
                .QueryNoTracking()
                .Where(item => item.Status == SecurityStatus.Enabled)
                .OrderBy(item => item.Sequence)
                .ThenBy(item => item.CreatedAt)
                .ToListAsync(cancellationToken);

            foreach (var menu in allEnabledMenus)
            {
                var deadline = menuMap.TryGetValue(menu.Id, out var existing)
                    ? MergeDeadline(existing.Deadline, superAdminDeadline)
                    : superAdminDeadline;

                menuMap[menu.Id] = new AuthorizedMenuDto(
                    menu.Id,
                    menu.ParentId,
                    menu.Type,
                    menu.Name,
                    menu.Description,
                    menu.Path,
                    menu.Icon,
                    menu.Sequence,
                    deadline);
            }
        }

        return new CurrentUserPermissionsDto(authorizedRoles, authorizedPermissions, menuMap.Values.ToArray());
    }

    private async Task<HashSet<Guid>> GetActiveEnabledRoleIdsAsync(
        Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var roleIds = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId && (item.Deadline == null || item.Deadline > now))
            .Select(item => item.RoleId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (roleIds.Count == 0)
            return [];

        var enabledIds = await roleRepository
            .QueryNoTracking()
            .Where(item => roleIds.Contains(item.Id) && item.Status == SecurityStatus.Enabled)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        return enabledIds.ToHashSet();
    }

    private async Task<List<Guid>> GetEnabledPermissionIdsAsync(
        HashSet<Guid> activeRoleIds, CancellationToken cancellationToken)
    {
        var permissionIds = await rolePermissionRepository
            .QueryNoTracking()
            .Where(item => activeRoleIds.Contains(item.RoleId))
            .Select(item => item.PermissionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (permissionIds.Count == 0)
            return [];

        return await permissionRepository
            .QueryNoTracking()
            .Where(item => permissionIds.Contains(item.Id) && item.Status == SecurityStatus.Enabled)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    private static DateTimeOffset? AggregateDeadline(IEnumerable<DateTimeOffset?> deadlines)
    {
        using var enumerator = deadlines.GetEnumerator();
        if (!enumerator.MoveNext())
            return null;

        var result = enumerator.Current;
        while (enumerator.MoveNext())
            result = MergeDeadline(result, enumerator.Current);

        return result;
    }

    private static DateTimeOffset? MergeDeadline(DateTimeOffset? current, DateTimeOffset? candidate)
    {
        if (current is null || candidate is null)
            return null;

        return current > candidate ? current : candidate;
    }
}
