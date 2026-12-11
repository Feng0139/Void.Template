using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Security;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Requests.Security;

namespace Void.IntegrationTest.Services.Security;

public sealed class UserRoleAndSuperAdminFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task FirstRegisteredAccount_AtomicallyClaimsBootstrapSuperAdmin()
    {
        var first = await this.RegisterAccountAsync("first_user");
        var second = await this.RegisterAccountAsync("second_user");

        await Run<IUserRoleService>(async service =>
        {
            (await service.CheckUserIsSuperAdminAsync(first.Id, TestCancellationToken)).ShouldBeTrue();
            (await service.CheckUserIsSuperAdminAsync(second.Id, TestCancellationToken)).ShouldBeFalse();
        });

        var firstRoles = (await SendAsync(new GetRolesByUserIdQuery(first.Id))).Data!;
        firstRoles.Roles.Single().Id.ShouldBe(RoleConstants.SuperAdminId);

        var secondRoles = (await SendAsync(new GetRolesByUserIdQuery(second.Id))).Data!;
        secondRoles.Roles.ShouldBeEmpty();
    }

    [Fact]
    public async Task AssignAndUnassignRoles_CreatesAndRemovesUserRoleAssignments()
    {
        await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");
        var role = await this.CreateRoleAsync("member");

        await SendAsync(new AssignRolesToUserCommand(bob.Id, [role.Id]));
        var assigned = (await SendAsync(new GetRolesByUserIdQuery(bob.Id))).Data!;
        assigned.UserRoles.Single().RoleId.ShouldBe(role.Id);

        // Idempotent re-assign does not duplicate
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [role.Id]));
        (await SendAsync(new GetRolesByUserIdQuery(bob.Id))).Data!.UserRoles.Count.ShouldBe(1);

        await SendAsync(new UnassignRolesFromUserCommand(bob.Id, [role.Id]));
        (await SendAsync(new GetRolesByUserIdQuery(bob.Id))).Data!.UserRoles.ShouldBeEmpty();
    }

    [Fact]
    public async Task AssignSuperAdminRole_RequiresActiveSuperAdmin()
    {
        var alice = await this.RegisterAccountAsync("alice");
        var bob = await this.RegisterAccountAsync("bob");
        var charlie = await this.RegisterAccountAsync("charlie");

        var denied = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new AssignRolesToUserCommand(charlie.Id, [RoleConstants.SuperAdminId]),
                SecurityUtil.AsUser(bob.Id, bob.UserName)));
        denied.ErrorCode.ShouldBe("RBAC_SUPERADMIN_REQUIRED");

        var deniedReplace = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new ReplaceUserRolesCommand(charlie.Id, [RoleConstants.SuperAdminId]),
                SecurityUtil.AsUser(bob.Id, bob.UserName)));
        deniedReplace.ErrorCode.ShouldBe("RBAC_SUPERADMIN_REQUIRED");

        // Active SuperAdmin succeeds
        await SendAsync(
            new AssignRolesToUserCommand(bob.Id, [RoleConstants.SuperAdminId]),
            SecurityUtil.AsUser(alice.Id, alice.UserName));

        await Run<IUserRoleService>(async service =>
            (await service.CheckUserIsSuperAdminAsync(bob.Id, TestCancellationToken)).ShouldBeTrue());
    }

    [Fact]
    public async Task BootstrapSuperAdmin_CannotBeRevokedReplacedOrExpiredByAnyoneIncludingSelf()
    {
        var bootstrap = await this.RegisterAccountAsync("bootstrap");
        var later = await this.RegisterAccountAsync("later_admin");

        await SendAsync(
            new AssignRolesToUserCommand(later.Id, [RoleConstants.SuperAdminId]),
            SecurityUtil.AsUser(bootstrap.Id, bootstrap.UserName));

        // Another SuperAdmin cannot revoke, replace away, or expire the bootstrap SuperAdmin.
        var unassignEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new UnassignRolesFromUserCommand(bootstrap.Id, [RoleConstants.SuperAdminId]),
                SecurityUtil.AsUser(later.Id, later.UserName)));
        unassignEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        var replaceEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new ReplaceUserRolesCommand(bootstrap.Id, []),
                SecurityUtil.AsUser(later.Id, later.UserName)));
        replaceEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        var deadlineEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new UpdateUserRoleDeadlineCommand(bootstrap.Id, RoleConstants.SuperAdminId, DateTimeOffset.UtcNow.AddDays(1)),
                SecurityUtil.AsUser(later.Id, later.UserName)));
        deadlineEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        // Even the bootstrap SuperAdmin themselves cannot remove or expire their own SuperAdmin role.
        var selfUnassignEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new UnassignRolesFromUserCommand(bootstrap.Id, [RoleConstants.SuperAdminId]),
                SecurityUtil.AsUser(bootstrap.Id, bootstrap.UserName)));
        selfUnassignEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        var selfReplaceEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new ReplaceUserRolesCommand(bootstrap.Id, []),
                SecurityUtil.AsUser(bootstrap.Id, bootstrap.UserName)));
        selfReplaceEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        var selfDeadlineEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(
                new UpdateUserRoleDeadlineCommand(bootstrap.Id, RoleConstants.SuperAdminId, DateTimeOffset.UtcNow.AddDays(7)),
                SecurityUtil.AsUser(bootstrap.Id, bootstrap.UserName)));
        selfDeadlineEx.ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
    }

    [Fact]
    public async Task LastPermanentActiveSuperAdmin_CannotBeUnassignedReplacedAwayOrGivenAnyDeadline()
    {
        var bootstrap = await this.RegisterAccountAsync("bootstrap_disabled");
        var alice = await this.RegisterAccountAsync("alice");
        await SendAsync(
            new AssignRolesToUserCommand(alice.Id, [RoleConstants.SuperAdminId]),
            SecurityUtil.AsUser(bootstrap.Id, bootstrap.UserName));

        // Disable the bootstrap account so alice becomes the sole permanent active SuperAdmin.
        await RunWithUnitOfWork<IRepository<UserAccount>>(async repo =>
        {
            var entity = await repo.GetByIdAsync(bootstrap.Id, TestCancellationToken);
            entity!.Status = Void.Message.Enum.Account.AccountStatus.Disabled;
        });

        var unassignEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(
                new UnassignRolesFromUserCommand(alice.Id, [RoleConstants.SuperAdminId]),
                SecurityUtil.AsUser(alice.Id, alice.UserName)));
        unassignEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");

        var replaceEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(
                new ReplaceUserRolesCommand(alice.Id, []),
                SecurityUtil.AsUser(alice.Id, alice.UserName)));
        replaceEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");

        var expireEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(
                new UpdateUserRoleDeadlineCommand(alice.Id, RoleConstants.SuperAdminId, DateTimeOffset.UtcNow.AddMinutes(-1)),
                SecurityUtil.AsUser(alice.Id, alice.UserName)));
        expireEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");

        var futureExpireEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(
                new UpdateUserRoleDeadlineCommand(alice.Id, RoleConstants.SuperAdminId, DateTimeOffset.UtcNow.AddDays(7)),
                SecurityUtil.AsUser(alice.Id, alice.UserName)));
        futureExpireEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");

        // Another temporary SuperAdmin (non-null deadline) does not satisfy the permanent SuperAdmin invariant.
        var bob = await this.RegisterAccountAsync("bob_temp_admin");
        await SendAsync(
            new AssignRolesToUserCommand(bob.Id, [RoleConstants.SuperAdminId], DateTimeOffset.UtcNow.AddDays(1)),
            SecurityUtil.AsUser(alice.Id, alice.UserName));

        var stillProtectedEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(
                new UpdateUserRoleDeadlineCommand(alice.Id, RoleConstants.SuperAdminId, DateTimeOffset.UtcNow.AddDays(2)),
                SecurityUtil.AsUser(alice.Id, alice.UserName)));
        stillProtectedEx.ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");
    }

    [Fact]
    public async Task ReplaceUserRoles_PreservesDeadlineForUnchangedRoles()
    {
        await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");
        var r1 = await this.CreateRoleAsync("r1");
        var r2 = await this.CreateRoleAsync("r2");

        var originalDeadline = DateTimeOffset.UtcNow.AddDays(7);
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [r1.Id], originalDeadline));

        var newRoleDeadline = DateTimeOffset.UtcNow.AddDays(30);
        await SendAsync(new ReplaceUserRolesCommand(bob.Id, [r1.Id, r2.Id], newRoleDeadline));

        var roles = (await SendAsync(new GetRolesByUserIdQuery(bob.Id))).Data!;
        roles.UserRoles.Count.ShouldBe(2);
        var r1Link = roles.UserRoles.Single(x => x.RoleId == r1.Id);
        var r2Link = roles.UserRoles.Single(x => x.RoleId == r2.Id);

        r1Link.Deadline.ShouldNotBeNull();
        Math.Abs((r1Link.Deadline.Value - originalDeadline).TotalSeconds).ShouldBeLessThan(1);
        r2Link.Deadline.ShouldNotBeNull();
        Math.Abs((r2Link.Deadline.Value - newRoleDeadline).TotalSeconds).ShouldBeLessThan(1);
    }

    [Fact]
    public async Task AssignAndReplaceUserRoles_EnforcesRoleConflictMatrix()
    {
        await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");
        var auditor = await this.CreateRoleAsync("auditor");
        var approver = await this.CreateRoleAsync("approver");

        await SendAsync(new AddRoleConflictMatrixCommand(auditor.Id, approver.Id));
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [auditor.Id]));

        var assignEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new AssignRolesToUserCommand(bob.Id, [approver.Id])));
        assignEx.ErrorCode.ShouldBe("RBAC_ROLE_CONFLICT_DETECTED");

        var replaceEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new ReplaceUserRolesCommand(bob.Id, [auditor.Id, approver.Id])));
        replaceEx.ErrorCode.ShouldBe("RBAC_ROLE_CONFLICT_DETECTED");

        // Replacing auditor with approver (mutually exclusive swap) succeeds
        await SendAsync(new ReplaceUserRolesCommand(bob.Id, [approver.Id]));
        (await SendAsync(new GetRolesByUserIdQuery(bob.Id))).Data!.UserRoles.Single().RoleId.ShouldBe(approver.Id);
    }

    [Fact]
    public async Task UpdateUserRoleDeadline_WhenAssignmentMissing_ThrowsNotFound()
    {
        var bob = await this.RegisterAccountAsync("bob");
        var role = await this.CreateRoleAsync("temp");

        var ex = await Should.ThrowAsync<NotFoundException>(() =>
            SendAsync(new UpdateUserRoleDeadlineCommand(bob.Id, role.Id, DateTimeOffset.UtcNow.AddHours(1))));
        ex.ErrorCode.ShouldBe("RBAC_USER_ROLE_NOT_FOUND");
    }
}
