using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Requests.Security;

namespace Void.Core.Services.Security;

public interface IRoleService
{
    Task<IReadOnlyList<RoleDto>> GetListAsync(
        GetRoleListQuery query, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoleTreeNodeDto>> GetTreeAsync(
        GetRoleTreeQuery query, CancellationToken cancellationToken = default);

    Task<RoleDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RoleDto> CreateAsync(CreateRoleCommand command, CancellationToken cancellationToken = default);

    Task<RoleDto> UpdateAsync(UpdateRoleCommand command, CancellationToken cancellationToken = default);

    Task DeleteCascadeAsync(DeleteRoleCascadeCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RoleConflictMatrixDto>> GetConflictMatrixListAsync(
        GetRoleConflictMatrixListQuery query, CancellationToken cancellationToken = default);

    Task<RoleConflictMatrixDto> AddConflictMatrixAsync(
        AddRoleConflictMatrixCommand command, CancellationToken cancellationToken = default);

    Task DeleteConflictMatrixAsync(
        DeleteRoleConflictMatrixCommand command, CancellationToken cancellationToken = default);

    Task EnsureNoRoleConflictsAsync(
        IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default);
}

public sealed class RoleService(
    IRepository<Role> roleRepository,
    IRepository<RoleConflictMatrix> conflictRepository,
    IRepository<UserRole> userRoleRepository,
    IRepository<SystemApiKeyRole> systemApiKeyRoleRepository,
    IRepository<RolePermission> rolePermissionRepository,
    IStringLocalizer<ErrorMessages> localizer)
    : IRoleService, IScopedDependency
{
    public async Task<IReadOnlyList<RoleDto>> GetListAsync(
        GetRoleListQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = roleRepository.QueryNoTracking();
        if (query.Status.HasValue)
            dbQuery = dbQuery.Where(item => item.Status == query.Status.Value);

        var roles = await dbQuery
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return roles.Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<RoleTreeNodeDto>> GetTreeAsync(
        GetRoleTreeQuery query, CancellationToken cancellationToken = default)
    {
        var roles = await GetListAsync(new GetRoleListQuery(query.Status), cancellationToken);

        return BuildTree(roles, Guid.Empty);
    }

    public async Task<RoleDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var role = await roleRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

        return ToDto(role);
    }

    public async Task<RoleDto> CreateAsync(CreateRoleCommand command, CancellationToken cancellationToken = default)
    {
        var code = command.Code.Trim();
        var normalizedCode = code.ToLowerInvariant();
        if (await roleRepository.AnyAsync(item => item.Code.ToLower() == normalizedCode, cancellationToken))
            throw new ConflictException(localizer.GetError("RBAC_ROLE_CODE_EXISTS"), "RBAC_ROLE_CODE_EXISTS");

        if (command.ParentId != Guid.Empty
            && !await roleRepository.AnyAsync(item => item.Id == command.ParentId, cancellationToken))
        {
            throw new NotFoundException(localizer.GetError("RBAC_ROLE_PARENT_NOT_FOUND"), "RBAC_ROLE_PARENT_NOT_FOUND");
        }

        var entity = new Role
        {
            Id = Guid.NewGuid(),
            ParentId = command.ParentId,
            Code = code,
            Name = command.Name.Trim(),
            Description = command.Description.Trim(),
            Sequence = command.Sequence,
            Status = command.Status,
            IsBuiltIn = false
        };

        await roleRepository.InsertAsync(entity, cancellationToken);

        return ToDto(entity);
    }

    public async Task<RoleDto> UpdateAsync(UpdateRoleCommand command, CancellationToken cancellationToken = default)
    {
        var role = await roleRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

        var code = command.Code.Trim();
        if (role.Id == RoleConstants.SuperAdminId
            && (command.Status != SecurityStatus.Enabled
                || !string.Equals(code, RoleConstants.SuperAdminCode, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_BUILTIN_ROLE_PROTECTED"), "RBAC_BUILTIN_ROLE_PROTECTED");
        }

        var normalizedCode = code.ToLowerInvariant();
        var codeExists = await roleRepository.AnyAsync(
            item => item.Id != command.Id && item.Code.ToLower() == normalizedCode, cancellationToken);
        if (codeExists)
            throw new ConflictException(localizer.GetError("RBAC_ROLE_CODE_EXISTS"), "RBAC_ROLE_CODE_EXISTS");

        if (command.ParentId != Guid.Empty)
        {
            if (command.ParentId == command.Id)
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");

            var allRoles = await roleRepository
                .QueryNoTracking()
                .Select(item => new { item.Id, item.ParentId })
                .ToListAsync(cancellationToken);

            if (allRoles.All(item => item.Id != command.ParentId))
                throw new NotFoundException(localizer.GetError("RBAC_ROLE_PARENT_NOT_FOUND"), "RBAC_ROLE_PARENT_NOT_FOUND");

            var descendants = CollectDescendants(command.Id, allRoles.Select(item => (item.Id, item.ParentId)));
            if (descendants.Contains(command.ParentId))
                throw new ConflictException(localizer.GetError("RBAC_HIERARCHY_CYCLE"), "RBAC_HIERARCHY_CYCLE");
        }

        role.ParentId = command.ParentId;
        role.Code = code;
        role.Name = command.Name.Trim();
        role.Description = command.Description.Trim();
        role.Sequence = command.Sequence;
        role.Status = command.Status;

        return ToDto(role);
    }

    public async Task DeleteCascadeAsync(DeleteRoleCascadeCommand command, CancellationToken cancellationToken = default)
    {
        var allRoles = await roleRepository.Query().ToListAsync(cancellationToken);
        var root = allRoles.SingleOrDefault(item => item.Id == command.Id)
            ?? throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

        var toDeleteIds = CollectDescendants(root.Id, allRoles.Select(item => (item.Id, item.ParentId)));
        toDeleteIds.Add(root.Id);

        var rolesToDelete = allRoles.Where(item => toDeleteIds.Contains(item.Id)).ToList();
        if (rolesToDelete.Any(item => item.IsBuiltIn))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_BUILTIN_ROLE_PROTECTED"), "RBAC_BUILTIN_ROLE_PROTECTED");
        }

        var userRoles = await userRoleRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);
        if (userRoles.Count > 0)
            await userRoleRepository.DeleteManyAsync(userRoles, cancellationToken);

        var systemApiKeyRoles = await systemApiKeyRoleRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);
        if (systemApiKeyRoles.Count > 0)
            await systemApiKeyRoleRepository.DeleteManyAsync(systemApiKeyRoles, cancellationToken);

        var rolePermissions = await rolePermissionRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);
        if (rolePermissions.Count > 0)
            await rolePermissionRepository.DeleteManyAsync(rolePermissions, cancellationToken);

        var conflicts = await conflictRepository
            .Query()
            .Where(item => toDeleteIds.Contains(item.RoleAId) || toDeleteIds.Contains(item.RoleBId))
            .ToListAsync(cancellationToken);
        if (conflicts.Count > 0)
            await conflictRepository.DeleteManyAsync(conflicts, cancellationToken);

        await roleRepository.DeleteManyAsync(rolesToDelete, cancellationToken);
    }

    public async Task<IReadOnlyList<RoleConflictMatrixDto>> GetConflictMatrixListAsync(
        GetRoleConflictMatrixListQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = conflictRepository.QueryNoTracking();
        if (query.RoleId.HasValue)
        {
            var roleId = query.RoleId.Value;
            dbQuery = dbQuery.Where(item => item.RoleAId == roleId || item.RoleBId == roleId);
        }

        var items = await dbQuery.OrderBy(item => item.CreatedAt).ToListAsync(cancellationToken);

        return items
            .Select(item => new RoleConflictMatrixDto(item.Id, item.RoleAId, item.RoleBId, item.CreatedAt))
            .ToArray();
    }

    public async Task<RoleConflictMatrixDto> AddConflictMatrixAsync(
        AddRoleConflictMatrixCommand command, CancellationToken cancellationToken = default)
    {
        if (command.RoleAId == command.RoleBId)
            throw new ConflictException(localizer.GetError("RBAC_ROLE_CONFLICT_SELF"), "RBAC_ROLE_CONFLICT_SELF");

        var (roleAId, roleBId) = NormalizePair(command.RoleAId, command.RoleBId);

        var existingRoleCount = await roleRepository
            .QueryNoTracking()
            .CountAsync(item => item.Id == roleAId || item.Id == roleBId, cancellationToken);
        if (existingRoleCount != 2)
            throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

        var exists = await conflictRepository.AnyAsync(
            item => item.RoleAId == roleAId && item.RoleBId == roleBId, cancellationToken);
        if (exists)
            throw new ConflictException(localizer.GetError("RBAC_ROLE_CONFLICT_EXISTS"), "RBAC_ROLE_CONFLICT_EXISTS");

        var entity = new RoleConflictMatrix
        {
            Id = Guid.NewGuid(),
            RoleAId = roleAId,
            RoleBId = roleBId
        };

        await conflictRepository.InsertAsync(entity, cancellationToken);

        return new RoleConflictMatrixDto(entity.Id, entity.RoleAId, entity.RoleBId, entity.CreatedAt);
    }

    public async Task DeleteConflictMatrixAsync(
        DeleteRoleConflictMatrixCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await conflictRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_ROLE_CONFLICT_NOT_FOUND"), "RBAC_ROLE_CONFLICT_NOT_FOUND");

        await conflictRepository.DeleteAsync(entity, cancellationToken);
    }

    public async Task EnsureNoRoleConflictsAsync(
        IReadOnlyCollection<Guid> roleIds, CancellationToken cancellationToken = default)
    {
        if (roleIds.Count < 2)
            return;

        var idSet = roleIds.ToHashSet();
        var hasConflict = await conflictRepository.AnyAsync(
            item => idSet.Contains(item.RoleAId) && idSet.Contains(item.RoleBId),
            cancellationToken);

        if (hasConflict)
            throw new ConflictException(localizer.GetError("RBAC_ROLE_CONFLICT_DETECTED"), "RBAC_ROLE_CONFLICT_DETECTED");
    }

    internal static RoleDto ToDto(Role entity)
    {
        return new RoleDto(
            entity.Id,
            entity.ParentId,
            entity.Code,
            entity.Name,
            entity.Description,
            entity.Sequence,
            entity.Status,
            entity.IsBuiltIn,
            entity.CreatedAt);
    }

    public static HashSet<Guid> CollectDescendants(Guid rootId, IEnumerable<(Guid Id, Guid ParentId)> items)
    {
        var childrenByParent = items.GroupBy(item => item.ParentId)
            .ToDictionary(group => group.Key, group => group.Select(item => item.Id).ToList());

        var result = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!childrenByParent.TryGetValue(current, out var children))
                continue;

            foreach (var childId in children)
            {
                if (result.Add(childId))
                    queue.Enqueue(childId);
            }
        }

        return result;
    }

    private static (Guid RoleAId, Guid RoleBId) NormalizePair(Guid a, Guid b)
    {
        return a.CompareTo(b) <= 0 ? (a, b) : (b, a);
    }

    private static IReadOnlyList<RoleTreeNodeDto> BuildTree(IReadOnlyList<RoleDto> all, Guid parentId)
    {
        return all
            .Where(item => item.ParentId == parentId)
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .Select(item => new RoleTreeNodeDto(
                item.Id,
                item.ParentId,
                item.Code,
                item.Name,
                item.Description,
                item.Sequence,
                item.Status,
                item.IsBuiltIn,
                item.CreatedAt,
                BuildTree(all, item.Id)))
            .ToArray();
    }
}
