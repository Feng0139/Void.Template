using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Dto.Security;

namespace Void.Core.Services.Security;

public interface ISystemApiKeyRoleService
{
    Task<SystemApiKeyRolesResultDto> GetRolesBySystemApiKeyIdAsync(
        Guid systemApiKeyId, CancellationToken cancellationToken = default);

    Task AssignRolesToSystemApiKeyAsync(
        AssignRolesToSystemApiKeyCommand command, CancellationToken cancellationToken = default);

    Task UnassignRolesFromSystemApiKeyAsync(
        UnassignRolesFromSystemApiKeyCommand command, CancellationToken cancellationToken = default);

    Task ReplaceSystemApiKeyRolesAsync(
        ReplaceSystemApiKeyRolesCommand command, CancellationToken cancellationToken = default);

    Task UpdateSystemApiKeyRoleDeadlineAsync(
        UpdateSystemApiKeyRoleDeadlineCommand command, CancellationToken cancellationToken = default);
}

public sealed class SystemApiKeyRoleService(
    IRepository<SystemApiKey> systemApiKeyRepository,
    IRepository<Role> roleRepository,
    IRepository<SystemApiKeyRole> systemApiKeyRoleRepository,
    IRoleService roleService,
    TimeProvider timeProvider,
    IStringLocalizer<ErrorMessages> localizer)
    : ISystemApiKeyRoleService, IScopedDependency
{
    public async Task<SystemApiKeyRolesResultDto> GetRolesBySystemApiKeyIdAsync(
        Guid systemApiKeyId, CancellationToken cancellationToken = default)
    {
        var keyRoles = await systemApiKeyRoleRepository
            .QueryNoTracking()
            .Where(item => item.SystemApiKeyId == systemApiKeyId)
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        if (keyRoles.Count == 0)
            return new SystemApiKeyRolesResultDto([], []);

        var roleIds = keyRoles.Select(item => item.RoleId).Distinct().ToArray();
        var roles = await roleRepository
            .QueryNoTracking()
            .Where(item => roleIds.Contains(item.Id))
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return new SystemApiKeyRolesResultDto(
            keyRoles
                .Select(item => new SystemApiKeyRoleDto(
                    item.Id, item.SystemApiKeyId, item.RoleId, item.Deadline, item.CreatedAt))
                .ToArray(),
            roles.Select(RoleService.ToDto).ToArray());
    }

    public async Task AssignRolesToSystemApiKeyAsync(
        AssignRolesToSystemApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        if (!await systemApiKeyRepository.AnyAsync(item => item.Id == command.SystemApiKeyId, cancellationToken))
            throw new NotFoundException(localizer.GetError("SYSTEM_API_KEY_NOT_FOUND"), "SYSTEM_API_KEY_NOT_FOUND");

        var roleIds = command.RoleIds.Distinct().ToArray();
        if (roleIds.Length == 0)
            return;

        EnsureNoSuperAdmin(roleIds);
        await EnsureRolesExistAsync(roleIds, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var existingRoles = await systemApiKeyRoleRepository
            .QueryNoTracking()
            .Where(item => item.SystemApiKeyId == command.SystemApiKeyId)
            .ToListAsync(cancellationToken);

        var existingRoleIds = existingRoles.Select(item => item.RoleId).ToHashSet();
        var newRoleIds = roleIds.Where(id => !existingRoleIds.Contains(id)).ToArray();
        if (newRoleIds.Length == 0)
            return;

        var activeExistingRoleIds = existingRoles
            .Where(item => item.Deadline == null || item.Deadline > now)
            .Select(item => item.RoleId);

        var combinedRoleIds = activeExistingRoleIds.Concat(newRoleIds).Distinct().ToArray();
        await roleService.EnsureNoRoleConflictsAsync(combinedRoleIds, cancellationToken);

        var toInsert = newRoleIds
            .Select(roleId => new SystemApiKeyRole
            {
                Id = Guid.NewGuid(),
                SystemApiKeyId = command.SystemApiKeyId,
                RoleId = roleId,
                Deadline = command.Deadline
            })
            .ToList();

        await systemApiKeyRoleRepository.InsertManyAsync(toInsert, cancellationToken);
    }

    public async Task UnassignRolesFromSystemApiKeyAsync(
        UnassignRolesFromSystemApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var roleIds = command.RoleIds.Distinct().ToArray();
        if (roleIds.Length == 0)
            return;

        var existing = await systemApiKeyRoleRepository
            .Query()
            .Where(item => item.SystemApiKeyId == command.SystemApiKeyId && roleIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
            await systemApiKeyRoleRepository.DeleteManyAsync(existing, cancellationToken);
    }

    public async Task ReplaceSystemApiKeyRolesAsync(
        ReplaceSystemApiKeyRolesCommand command, CancellationToken cancellationToken = default)
    {
        if (!await systemApiKeyRepository.AnyAsync(item => item.Id == command.SystemApiKeyId, cancellationToken))
            throw new NotFoundException(localizer.GetError("SYSTEM_API_KEY_NOT_FOUND"), "SYSTEM_API_KEY_NOT_FOUND");

        var targetIds = command.RoleIds.Distinct().ToArray();
        EnsureNoSuperAdmin(targetIds);
        await EnsureRolesExistAsync(targetIds, cancellationToken);
        await roleService.EnsureNoRoleConflictsAsync(targetIds, cancellationToken);

        var existing = await systemApiKeyRoleRepository
            .Query()
            .Where(item => item.SystemApiKeyId == command.SystemApiKeyId)
            .ToListAsync(cancellationToken);

        var targetSet = targetIds.ToHashSet();
        var toRemove = existing.Where(item => !targetSet.Contains(item.RoleId)).ToList();
        if (toRemove.Count > 0)
            await systemApiKeyRoleRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingSet = existing.Select(item => item.RoleId).ToHashSet();
        var toAdd = targetIds
            .Where(id => !existingSet.Contains(id))
            .Select(id => new SystemApiKeyRole
            {
                Id = Guid.NewGuid(),
                SystemApiKeyId = command.SystemApiKeyId,
                RoleId = id,
                Deadline = command.Deadline
            })
            .ToList();

        if (toAdd.Count > 0)
            await systemApiKeyRoleRepository.InsertManyAsync(toAdd, cancellationToken);
    }

    public async Task UpdateSystemApiKeyRoleDeadlineAsync(
        UpdateSystemApiKeyRoleDeadlineCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await systemApiKeyRoleRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.SystemApiKeyId == command.SystemApiKeyId && item.RoleId == command.RoleId,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_SYSTEM_API_KEY_ROLE_NOT_FOUND"), "RBAC_SYSTEM_API_KEY_ROLE_NOT_FOUND");

        entity.Deadline = command.Deadline;
    }

    private void EnsureNoSuperAdmin(Guid[] roleIds)
    {
        if (roleIds.Contains(RoleConstants.SuperAdminId))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_SYSTEM_API_KEY_SUPERADMIN_FORBIDDEN"),
                "RBAC_SYSTEM_API_KEY_SUPERADMIN_FORBIDDEN");
        }
    }

    private async Task EnsureRolesExistAsync(Guid[] roleIds, CancellationToken cancellationToken)
    {
        if (roleIds.Length == 0)
            return;

        var count = await roleRepository
            .QueryNoTracking()
            .CountAsync(item => roleIds.Contains(item.Id), cancellationToken);

        if (count != roleIds.Length)
            throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");
    }
}
