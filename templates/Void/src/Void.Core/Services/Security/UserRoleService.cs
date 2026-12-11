using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Account;
using Void.Message.Enum.Security;

namespace Void.Core.Services.Security;

public interface IUserRoleService
{
    Task<UserRolesResultDto> GetRolesByUserIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task AssignRolesToUserAsync(AssignRolesToUserCommand command, CancellationToken cancellationToken = default);

    Task UnassignRolesFromUserAsync(UnassignRolesFromUserCommand command, CancellationToken cancellationToken = default);

    Task ReplaceUserRolesAsync(ReplaceUserRolesCommand command, CancellationToken cancellationToken = default);

    Task UpdateUserRoleDeadlineAsync(
        UpdateUserRoleDeadlineCommand command, CancellationToken cancellationToken = default);

    Task<bool> CheckUserIsSuperAdminAsync(Guid accountId, CancellationToken cancellationToken = default);
}

public sealed class UserRoleService(
    IRepository<UserAccount> accountRepository,
    IRepository<Role> roleRepository,
    IRepository<UserRole> userRoleRepository,
    IRepository<SecurityBootstrapClaim> bootstrapClaimRepository,
    IRoleService roleService,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IStringLocalizer<ErrorMessages> localizer)
    : IUserRoleService, IScopedDependency
{
    public async Task<UserRolesResultDto> GetRolesByUserIdAsync(
        Guid accountId, CancellationToken cancellationToken = default)
    {
        var userRoles = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId)
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        if (userRoles.Count == 0)
            return new UserRolesResultDto([], []);

        var roleIds = userRoles.Select(item => item.RoleId).Distinct().ToArray();
        var roles = await roleRepository
            .QueryNoTracking()
            .Where(item => roleIds.Contains(item.Id))
            .OrderBy(item => item.Sequence)
            .ThenBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return new UserRolesResultDto(
            userRoles.Select(item => new UserRoleDto(item.Id, item.AccountId, item.RoleId, item.Deadline, item.CreatedAt)).ToArray(),
            roles.Select(RoleService.ToDto).ToArray());
    }

    public async Task AssignRolesToUserAsync(
        AssignRolesToUserCommand command, CancellationToken cancellationToken = default)
    {
        if (!await accountRepository.AnyAsync(item => item.Id == command.AccountId, cancellationToken))
            throw new NotFoundException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        var roleIds = command.RoleIds.Distinct().ToArray();
        if (roleIds.Length == 0)
            return;

        if (roleIds.Contains(RoleConstants.SuperAdminId)
            && !await CurrentUserCanManageSuperAdminAsync(cancellationToken))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
        }

        await EnsureRolesExistAsync(roleIds, cancellationToken);

        var now = timeProvider.GetUtcNow();
        var existingUserRoles = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == command.AccountId)
            .ToListAsync(cancellationToken);

        var existingRoleIds = existingUserRoles.Select(item => item.RoleId).ToHashSet();
        var newRoleIds = roleIds.Where(id => !existingRoleIds.Contains(id)).ToArray();
        if (newRoleIds.Length == 0)
            return;

        var activeExistingRoleIds = existingUserRoles
            .Where(item => item.Deadline == null || item.Deadline > now)
            .Select(item => item.RoleId);

        var combinedRoleIds = activeExistingRoleIds.Concat(newRoleIds).Distinct().ToArray();
        await roleService.EnsureNoRoleConflictsAsync(combinedRoleIds, cancellationToken);

        var toInsert = newRoleIds
            .Select(roleId => new UserRole
            {
                Id = Guid.NewGuid(),
                AccountId = command.AccountId,
                RoleId = roleId,
                Deadline = command.Deadline
            })
            .ToList();

        await userRoleRepository.InsertManyAsync(toInsert, cancellationToken);
    }

    public async Task UnassignRolesFromUserAsync(
        UnassignRolesFromUserCommand command, CancellationToken cancellationToken = default)
    {
        var roleIds = command.RoleIds.Distinct().ToArray();
        if (roleIds.Length == 0)
            return;

        if (roleIds.Contains(RoleConstants.SuperAdminId))
        {
            await GuardSuperAdminRemovalAsync(command.AccountId, cancellationToken);
        }

        var existing = await userRoleRepository
            .Query()
            .Where(item => item.AccountId == command.AccountId && roleIds.Contains(item.RoleId))
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
            await userRoleRepository.DeleteManyAsync(existing, cancellationToken);
    }

    public async Task ReplaceUserRolesAsync(
        ReplaceUserRolesCommand command, CancellationToken cancellationToken = default)
    {
        if (!await accountRepository.AnyAsync(item => item.Id == command.AccountId, cancellationToken))
            throw new NotFoundException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        var targetIds = command.RoleIds.Distinct().ToArray();
        await EnsureRolesExistAsync(targetIds, cancellationToken);
        await roleService.EnsureNoRoleConflictsAsync(targetIds, cancellationToken);

        var existing = await userRoleRepository
            .Query()
            .Where(item => item.AccountId == command.AccountId)
            .ToListAsync(cancellationToken);

        var hadSuperAdmin = existing.Any(item => item.RoleId == RoleConstants.SuperAdminId);
        var willHaveSuperAdmin = targetIds.Contains(RoleConstants.SuperAdminId);

        if (!hadSuperAdmin && willHaveSuperAdmin
            && !await CurrentUserCanManageSuperAdminAsync(cancellationToken))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
        }

        if (hadSuperAdmin && !willHaveSuperAdmin)
        {
            await GuardSuperAdminRemovalAsync(command.AccountId, cancellationToken);
        }

        var targetSet = targetIds.ToHashSet();
        var toRemove = existing.Where(item => !targetSet.Contains(item.RoleId)).ToList();
        if (toRemove.Count > 0)
            await userRoleRepository.DeleteManyAsync(toRemove, cancellationToken);

        var existingSet = existing.Select(item => item.RoleId).ToHashSet();
        var toAdd = targetIds
            .Where(id => !existingSet.Contains(id))
            .Select(id => new UserRole
            {
                Id = Guid.NewGuid(),
                AccountId = command.AccountId,
                RoleId = id,
                Deadline = command.Deadline
            })
            .ToList();

        if (toAdd.Count > 0)
            await userRoleRepository.InsertManyAsync(toAdd, cancellationToken);
    }

    public async Task UpdateUserRoleDeadlineAsync(
        UpdateUserRoleDeadlineCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await userRoleRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.AccountId == command.AccountId && item.RoleId == command.RoleId,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("RBAC_USER_ROLE_NOT_FOUND"), "RBAC_USER_ROLE_NOT_FOUND");

        if (command.RoleId == RoleConstants.SuperAdminId)
        {
            if (await IsBootstrapSuperAdminProtectedAsync(command.AccountId, cancellationToken))
            {
                throw new ForbiddenException(
                    localizer.GetError("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED"), "RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
            }

            if (!await CurrentUserCanManageSuperAdminAsync(cancellationToken))
            {
                throw new ForbiddenException(
                    localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
            }

            if (command.Deadline.HasValue
                && await WouldLeaveNoPermanentActiveSuperAdminAsync(command.AccountId, cancellationToken))
            {
                throw new ConflictException(
                    localizer.GetError("RBAC_LAST_SUPERADMIN_REQUIRED"), "RBAC_LAST_SUPERADMIN_REQUIRED");
            }
        }

        entity.Deadline = command.Deadline;
    }

    public async Task<bool> CheckUserIsSuperAdminAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        if (accountId == Guid.Empty)
            return false;

        var now = timeProvider.GetUtcNow();
        var superAdminEnabled = await roleRepository.AnyAsync(
            item => item.Id == RoleConstants.SuperAdminId && item.Status == SecurityStatus.Enabled,
            cancellationToken);

        if (!superAdminEnabled)
            return false;

        return await userRoleRepository.AnyAsync(
            item => item.AccountId == accountId
                    && item.RoleId == RoleConstants.SuperAdminId
                    && (item.Deadline == null || item.Deadline > now),
            cancellationToken);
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

    private async Task GuardSuperAdminRemovalAsync(Guid targetAccountId, CancellationToken cancellationToken)
    {
        if (await IsBootstrapSuperAdminProtectedAsync(targetAccountId, cancellationToken))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED"), "RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
        }

        if (!await CurrentUserCanManageSuperAdminAsync(cancellationToken))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
        }

        if (await WouldLeaveNoPermanentActiveSuperAdminAsync(targetAccountId, cancellationToken))
        {
            throw new ConflictException(
                localizer.GetError("RBAC_LAST_SUPERADMIN_REQUIRED"), "RBAC_LAST_SUPERADMIN_REQUIRED");
        }
    }

    private Task<bool> CurrentUserCanManageSuperAdminAsync(CancellationToken cancellationToken)
    {
        if (currentUser.Id is not { } currentAccountId || currentAccountId == Guid.Empty)
            return Task.FromResult(false);

        return CheckUserIsSuperAdminAsync(currentAccountId, cancellationToken);
    }

    private async Task<bool> IsBootstrapSuperAdminProtectedAsync(
        Guid targetAccountId, CancellationToken cancellationToken)
    {
        var claim = await bootstrapClaimRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == RoleConstants.SuperAdminBootstrapClaim, cancellationToken);

        return claim is not null && claim.AccountId == targetAccountId;
    }

    private async Task<bool> WouldLeaveNoPermanentActiveSuperAdminAsync(
        Guid excludedAccountId, CancellationToken cancellationToken)
    {
        var permanentSuperAdminAccountIds = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.RoleId == RoleConstants.SuperAdminId
                           && item.AccountId != excludedAccountId
                           && item.Deadline == null)
            .Select(item => item.AccountId)
            .ToListAsync(cancellationToken);

        if (permanentSuperAdminAccountIds.Count == 0)
            return true;

        var hasAnotherActive = await accountRepository.AnyAsync(
            account => permanentSuperAdminAccountIds.Contains(account.Id)
                       && account.Status == AccountStatus.Active,
            cancellationToken);

        return !hasAnotherActive;
    }
}
