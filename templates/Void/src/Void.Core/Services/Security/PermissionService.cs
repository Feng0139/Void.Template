using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;

namespace Void.Core.Services.Security;

public interface IPermissionService
{
    Task<IReadOnlyList<PermissionDto>> GetListAsync(
        GetPermissionListQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionTreeNodeDto>> GetTreeAsync(
        GetPermissionTreeQuery query, CancellationToken cancellationToken = default);

    Task<PermissionDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PermissionDto> CreateAsync(CreatePermissionCommand command, CancellationToken cancellationToken = default);

    Task<PermissionDto> UpdateAsync(UpdatePermissionCommand command, CancellationToken cancellationToken = default);

    Task DeleteCascadeAsync(DeletePermissionCascadeCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionDto>> GetPermissionsByRoleIdAsync(
        Guid roleId, CancellationToken cancellationToken = default);

    Task ReplaceRolePermissionsAsync(
        ReplaceRolePermissionsCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MenuDto>> GetMenusByPermissionIdAsync(
        Guid permissionId, CancellationToken cancellationToken = default);

    Task ReplacePermissionMenusAsync(
        ReplacePermissionMenusCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionEndpointDto>> GetEndpointsByPermissionIdAsync(
        Guid permissionId, CancellationToken cancellationToken = default);

    Task ReplacePermissionEndpointsAsync(
        ReplacePermissionEndpointsCommand command, CancellationToken cancellationToken = default);
}

public sealed class PermissionService(
    IRepository<Permission> permissionRepository,
    IRepository<Role> roleRepository,
    IRepository<RolePermission> rolePermissionRepository,
    IRepository<Menu> menuRepository,
    IRepository<PermissionMenu> permissionMenuRepository,
    IRepository<PermissionEndpoint> permissionEndpointRepository,
    IOptions<SecurityOptions> securityOptions,
    IStringLocalizer<ErrorMessages> localizer)
    : IPermissionService, IScopedDependency
{
    public async Task<IReadOnlyList<PermissionDto>> GetListAsync(
        GetPermissionListQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = permissionRepository.QueryNoTracking();
        if (query.Status.HasValue)
            dbQuery = dbQuery.Where(item => item.Status == query.Status.Value);

        var items = await dbQuery
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<PermissionTreeNodeDto>> GetTreeAsync(
        GetPermissionTreeQuery query, CancellationToken cancellationToken = default)
    {
        var all = await GetListAsync(new GetPermissionListQuery(query.Status), cancellationToken);

        return BuildTree(all, Guid.Empty);
    }

    public async Task<PermissionDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await permissionRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");

        return ToDto(entity);
    }

    public async Task<PermissionDto> CreateAsync(
        CreatePermissionCommand command, CancellationToken cancellationToken = default)
    {
        var code = command.Code.Trim();
        var normalizedCode = code.ToLowerInvariant();
        if (await permissionRepository.AnyAsync(item => item.Code.ToLower() == normalizedCode, cancellationToken))
            throw new ConflictException(
                localizer.GetError("RBAC_PERMISSION_CODE_EXISTS"), "RBAC_PERMISSION_CODE_EXISTS");

        if (command.ParentId != Guid.Empty
            && !await permissionRepository.AnyAsync(item => item.Id == command.ParentId, cancellationToken))
        {
            throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_PARENT_NOT_FOUND"), "RBAC_PERMISSION_PARENT_NOT_FOUND");
        }

        var entity = new Permission
        {
            Id = Guid.NewGuid(),
            ParentId = command.ParentId,
            Type = command.Type,
            Code = code,
            Name = command.Name.Trim(),
            Description = command.Description.Trim(),
            Sequence = command.Sequence,
            Status = command.Status
        };

        await permissionRepository.InsertAsync(entity, cancellationToken);

        return ToDto(entity);
    }

    public async Task<PermissionDto> UpdateAsync(
        UpdatePermissionCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await permissionRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");

        var code = command.Code.Trim();
        var normalizedCode = code.ToLowerInvariant();
        var codeExists = await permissionRepository.AnyAsync(
            item => item.Id != command.Id && item.Code.ToLower() == normalizedCode, cancellationToken);
        if (codeExists)
            throw new ConflictException(
                localizer.GetError("RBAC_PERMISSION_CODE_EXISTS"), "RBAC_PERMISSION_CODE_EXISTS");

        if (command.ParentId != Guid.Empty)
        {
            if (command.ParentId == command.Id)
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");

            var all = await permissionRepository
                .QueryNoTracking()
                .Select(item => new { item.Id, item.ParentId })
                .ToListAsync(cancellationToken);

            if (all.All(item => item.Id != command.ParentId))
                throw new NotFoundException(
                    localizer.GetError("RBAC_PERMISSION_PARENT_NOT_FOUND"), "RBAC_PERMISSION_PARENT_NOT_FOUND");

            var descendants = RoleService.CollectDescendants(command.Id, all.Select(item => (item.Id, item.ParentId)));
            if (descendants.Contains(command.ParentId))
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");
        }

        entity.ParentId = command.ParentId;
        entity.Type = command.Type;
        entity.Code = code;
        entity.Name = command.Name.Trim();
        entity.Description = command.Description.Trim();
        entity.Sequence = command.Sequence;
        entity.Status = command.Status;

        return ToDto(entity);
    }

    public async Task DeleteCascadeAsync(
        DeletePermissionCascadeCommand command, CancellationToken cancellationToken = default)
    {
        var all = await permissionRepository.Query().ToListAsync(cancellationToken);
        var root = all.SingleOrDefault(item => item.Id == command.Id)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");

        var toDeleteIds = RoleService.CollectDescendants(root.Id, all.Select(item => (item.Id, item.ParentId)));
        toDeleteIds.Add(root.Id);

        var rolePermissions = await rolePermissionRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.PermissionId))
            .ToListAsync(cancellationToken);
        if (rolePermissions.Count > 0)
            await rolePermissionRepository.DeleteManyAsync(rolePermissions, cancellationToken);

        var permissionMenus = await permissionMenuRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.PermissionId))
            .ToListAsync(cancellationToken);
        if (permissionMenus.Count > 0)
            await permissionMenuRepository.DeleteManyAsync(permissionMenus, cancellationToken);

        var permissionEndpoints = await permissionEndpointRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.PermissionId))
            .ToListAsync(cancellationToken);
        if (permissionEndpoints.Count > 0)
            await permissionEndpointRepository.DeleteManyAsync(permissionEndpoints, cancellationToken);

        var permissionsToDelete = all.Where(item => toDeleteIds.Contains(item.Id)).ToList();
        await permissionRepository.DeleteManyAsync(permissionsToDelete, cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionDto>> GetPermissionsByRoleIdAsync(
        Guid roleId, CancellationToken cancellationToken = default)
    {
        var permissionIds = await rolePermissionRepository
            .QueryNoTracking()
            .Where(item => item.RoleId == roleId)
            .Select(item => item.PermissionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (permissionIds.Count == 0)
            return [];

        var permissions = await permissionRepository
            .QueryNoTracking()
            .Where(item => permissionIds.Contains(item.Id))
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return permissions.Select(ToDto).ToArray();
    }

    public async Task ReplaceRolePermissionsAsync(
        ReplaceRolePermissionsCommand command, CancellationToken cancellationToken = default)
    {
        if (!await roleRepository.AnyAsync(item => item.Id == command.RoleId, cancellationToken))
            throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

        var targetIds = command.PermissionIds.Distinct().ToArray();
        if (targetIds.Length > 0)
        {
            var foundCount = await permissionRepository
                .QueryNoTracking()
                .CountAsync(item => targetIds.Contains(item.Id), cancellationToken);
            if (foundCount != targetIds.Length)
                throw new NotFoundException(
                    localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");
        }

        var existing = await rolePermissionRepository
            .Query()
            .Where(item => item.RoleId == command.RoleId)
            .ToListAsync(cancellationToken);

        var toRemove = existing.Where(item => !targetIds.Contains(item.PermissionId)).ToList();
        if (toRemove.Count > 0)
            await rolePermissionRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingIds = existing.Select(item => item.PermissionId).ToHashSet();
        var toAdd = targetIds
            .Where(id => !existingIds.Contains(id))
            .Select(id => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = command.RoleId,
                PermissionId = id
            })
            .ToList();

        if (toAdd.Count > 0)
            await rolePermissionRepository.InsertManyAsync(toAdd, cancellationToken);
    }

    public async Task<IReadOnlyList<MenuDto>> GetMenusByPermissionIdAsync(
        Guid permissionId, CancellationToken cancellationToken = default)
    {
        var menuIds = await permissionMenuRepository
            .QueryNoTracking()
            .Where(item => item.PermissionId == permissionId)
            .Select(item => item.MenuId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (menuIds.Count == 0)
            return [];

        var menus = await menuRepository
            .QueryNoTracking()
            .Where(item => menuIds.Contains(item.Id))
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return menus.Select(MenuService.ToDto).ToArray();
    }

    public async Task ReplacePermissionMenusAsync(
        ReplacePermissionMenusCommand command, CancellationToken cancellationToken = default)
    {
        if (!await permissionRepository.AnyAsync(item => item.Id == command.PermissionId, cancellationToken))
            throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");

        var targetIds = command.MenuIds.Distinct().ToArray();
        if (targetIds.Length > 0)
        {
            var foundCount = await menuRepository
                .QueryNoTracking()
                .CountAsync(item => targetIds.Contains(item.Id), cancellationToken);
            if (foundCount != targetIds.Length)
                throw new NotFoundException(localizer.GetError("RBAC_MENU_NOT_FOUND"), "RBAC_MENU_NOT_FOUND");
        }

        var existing = await permissionMenuRepository
            .Query()
            .Where(item => item.PermissionId == command.PermissionId)
            .ToListAsync(cancellationToken);

        var toRemove = existing.Where(item => !targetIds.Contains(item.MenuId)).ToList();
        if (toRemove.Count > 0)
            await permissionMenuRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingIds = existing.Select(item => item.MenuId).ToHashSet();
        var toAdd = targetIds
            .Where(id => !existingIds.Contains(id))
            .Select(id => new PermissionMenu
            {
                Id = Guid.NewGuid(),
                PermissionId = command.PermissionId,
                MenuId = id
            })
            .ToList();

        if (toAdd.Count > 0)
            await permissionMenuRepository.InsertManyAsync(toAdd, cancellationToken);
    }

    public async Task<IReadOnlyList<PermissionEndpointDto>> GetEndpointsByPermissionIdAsync(
        Guid permissionId, CancellationToken cancellationToken = default)
    {
        var items = await permissionEndpointRepository
            .QueryNoTracking()
            .Where(item => item.PermissionId == permissionId)
            .OrderBy(item => item.ServiceName)
            .ThenBy(item => item.Endpoint)
            .ThenBy(item => item.Method)
            .ToListAsync(cancellationToken);

        return items
            .Select(item => new PermissionEndpointDto(
                item.Id, item.PermissionId, item.ServiceName, item.Endpoint, item.Method))
            .ToArray();
    }

    public async Task ReplacePermissionEndpointsAsync(
        ReplacePermissionEndpointsCommand command, CancellationToken cancellationToken = default)
    {
        if (!await permissionRepository.AnyAsync(item => item.Id == command.PermissionId, cancellationToken))
            throw new NotFoundException(
                localizer.GetError("RBAC_PERMISSION_NOT_FOUND"), "RBAC_PERMISSION_NOT_FOUND");

        var defaultServiceName = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);
        var normalizedTargets = command.Endpoints
            .Select(item => (
                ServiceName: SecurityEndpointNormalizer.NormalizeServiceName(item.ServiceName, defaultServiceName),
                Endpoint: NormalizeEndpoint(item.Endpoint),
                Method: SecurityEndpointNormalizer.NormalizeMethod(item.Method)))
            .Distinct()
            .ToArray();

        var existing = await permissionEndpointRepository
            .Query()
            .Where(item => item.PermissionId == command.PermissionId)
            .ToListAsync(cancellationToken);

        var targetSet = normalizedTargets.ToHashSet();
        var toRemove = existing
            .Where(item => !targetSet.Contains((
                SecurityEndpointNormalizer.NormalizeServiceName(item.ServiceName, defaultServiceName),
                NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method))))
            .ToList();
        if (toRemove.Count > 0)
            await permissionEndpointRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingSet = existing
            .Select(item => (
                SecurityEndpointNormalizer.NormalizeServiceName(item.ServiceName, defaultServiceName),
                NormalizeEndpoint(item.Endpoint),
                SecurityEndpointNormalizer.NormalizeMethod(item.Method)))
            .ToHashSet();

        var toAdd = normalizedTargets
            .Where(target => !existingSet.Contains(target))
            .Select(target => new PermissionEndpoint
            {
                Id = Guid.NewGuid(),
                PermissionId = command.PermissionId,
                ServiceName = target.ServiceName,
                Endpoint = target.Endpoint,
                Method = target.Method
            })
            .ToList();

        if (toAdd.Count > 0)
            await permissionEndpointRepository.InsertManyAsync(toAdd, cancellationToken);
    }

    public static string NormalizeEndpoint(string endpoint) =>
        SecurityEndpointNormalizer.NormalizeEndpoint(endpoint);

    internal static PermissionDto ToDto(Permission entity)
    {
        return new PermissionDto(
            entity.Id,
            entity.ParentId,
            entity.Type,
            entity.Code,
            entity.Name,
            entity.Description,
            entity.Sequence,
            entity.Status,
            entity.CreatedAt);
    }

    private static IReadOnlyList<PermissionTreeNodeDto> BuildTree(IReadOnlyList<PermissionDto> all, Guid parentId)
    {
        return all
            .Where(item => item.ParentId == parentId)
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .Select(item => new PermissionTreeNodeDto(
                item.Id,
                item.ParentId,
                item.Type,
                item.Code,
                item.Name,
                item.Description,
                item.Sequence,
                item.Status,
                item.CreatedAt,
                BuildTree(all, item.Id)))
            .ToArray();
    }
}
