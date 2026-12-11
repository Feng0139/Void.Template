using FluentValidation;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Enum.Security;
using Void.Message.Requests.Security;

namespace Void.IntegrationTest.Services.Security;

public sealed class RoleServiceFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task CreateGetAndTree_PersistsRolesAndBuildsHierarchy()
    {
        var parent = await this.CreateRoleAsync("ops", "Operations", sequence: 1);
        var child = await this.CreateRoleAsync("ops_viewer", "Ops Viewer", parentId: parent.Id, sequence: 2);
        var disabled = await this.CreateRoleAsync("legacy", "Legacy", status: SecurityStatus.Disabled, sequence: 3);

        var fetched = (await SendAsync(new GetRoleByIdQuery(child.Id))).Data!;
        fetched.ParentId.ShouldBe(parent.Id);
        fetched.Code.ShouldBe("ops_viewer");

        var enabledList = (await SendAsync(new GetRoleListQuery(SecurityStatus.Enabled))).Data!;
        enabledList.ShouldContain(r => r.Id == parent.Id);
        enabledList.ShouldContain(r => r.Id == child.Id);
        enabledList.ShouldNotContain(r => r.Id == disabled.Id);

        var tree = (await SendAsync(new GetRoleTreeQuery(SecurityStatus.Enabled))).Data!;
        var opsNode = tree.Single(r => r.Id == parent.Id);
        opsNode.Children.Single().Id.ShouldBe(child.Id);
    }

    [Fact]
    public async Task CreateRole_WithDuplicateCodeCaseInsensitive_ThrowsConflict()
    {
        await this.CreateRoleAsync("editor");

        var ex = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new CreateRoleCommand(Guid.Empty, "EDITOR", "Editor 2", "Dup")));
        ex.ErrorCode.ShouldBe("RBAC_ROLE_CODE_EXISTS");
    }

    [Fact]
    public async Task CreateRole_WithMissingParent_ThrowsNotFound()
    {
        var ex = await Should.ThrowAsync<NotFoundException>(() =>
            SendAsync(new CreateRoleCommand(Guid.NewGuid(), "orphan", "Orphan", "No parent")));
        ex.ErrorCode.ShouldBe("RBAC_ROLE_PARENT_NOT_FOUND");
    }

    [Fact]
    public async Task UpdateRole_RejectsHierarchyCycleAndBuiltInSuperAdminTampering()
    {
        await this.RegisterAccountAsync("bootstrap_admin");
        var parent = await this.CreateRoleAsync("parent_r");
        var child = await this.CreateRoleAsync("child_r", parentId: parent.Id);

        var selfCycle = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new UpdateRoleCommand(parent.Id, parent.Id, "parent_r", "Parent", "Desc", 0, SecurityStatus.Enabled)));
        selfCycle.ErrorCode.ShouldBe("RBAC_HIERARCHY_CYCLE");

        var descendantCycle = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new UpdateRoleCommand(parent.Id, child.Id, "parent_r", "Parent", "Desc", 0, SecurityStatus.Enabled)));
        descendantCycle.ErrorCode.ShouldBe("RBAC_HIERARCHY_CYCLE");

        var disableBuiltIn = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new UpdateRoleCommand(
                RoleConstants.SuperAdminId, Guid.Empty, RoleConstants.SuperAdminCode, "SuperAdmin", "Desc", 0, SecurityStatus.Disabled)));
        disableBuiltIn.ErrorCode.ShouldBe("RBAC_BUILTIN_ROLE_PROTECTED");
    }

    [Fact]
    public async Task DeleteRoleCascade_RemovesDescendantsUserRolesPermissionsAndConflicts()
    {
        var user = await this.RegisterAccountAsync("alice");
        var parent = await this.CreateRoleAsync("team");
        var child = await this.CreateRoleAsync("team_member", parentId: parent.Id);
        var other = await this.CreateRoleAsync("other_role");
        var perm = await this.CreatePermissionAsync("team:read");

        await SendAsync(new AssignRolesToUserCommand(user.Id, [child.Id]));
        await SendAsync(new ReplaceRolePermissionsCommand(child.Id, [perm.Id]));
        await SendAsync(new AddRoleConflictMatrixCommand(child.Id, other.Id));

        await SendAsync(new DeleteRoleCascadeCommand(parent.Id));

        await Run<IRepository<Role>, IRepository<UserRole>>(async (roleRepo, userRoleRepo) =>
        {
            (await roleRepo.AnyAsync(r => r.Id == parent.Id || r.Id == child.Id, TestCancellationToken)).ShouldBeFalse();
            (await userRoleRepo.AnyAsync(ur => ur.RoleId == child.Id, TestCancellationToken)).ShouldBeFalse();
        });

        await Run<IRepository<RolePermission>, IRepository<RoleConflictMatrix>>(async (rpRepo, conflictRepo) =>
        {
            (await rpRepo.AnyAsync(rp => rp.RoleId == child.Id, TestCancellationToken)).ShouldBeFalse();
            (await conflictRepo.AnyAsync(c => c.RoleAId == child.Id || c.RoleBId == child.Id, TestCancellationToken)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task DeleteRoleCascade_BuiltInSuperAdmin_ThrowsForbidden()
    {
        await this.RegisterAccountAsync("bootstrap_admin");

        var ex = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new DeleteRoleCascadeCommand(RoleConstants.SuperAdminId)));
        ex.ErrorCode.ShouldBe("RBAC_BUILTIN_ROLE_PROTECTED");
    }

    [Fact]
    public async Task RoleConflictMatrix_RejectsSelfAndReverseDuplicate_AndSupportsFilterAndDelete()
    {
        var roleA = await this.CreateRoleAsync("role_a");
        var roleB = await this.CreateRoleAsync("role_b");

        var selfEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new AddRoleConflictMatrixCommand(roleA.Id, roleA.Id)));
        selfEx.ErrorCode.ShouldBe("RBAC_ROLE_CONFLICT_SELF");

        var created = (await SendAsync(new AddRoleConflictMatrixCommand(roleA.Id, roleB.Id))).Data!;

        var dupEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new AddRoleConflictMatrixCommand(roleB.Id, roleA.Id)));
        dupEx.ErrorCode.ShouldBe("RBAC_ROLE_CONFLICT_EXISTS");

        var filtered = (await SendAsync(new GetRoleConflictMatrixListQuery(roleB.Id))).Data!;
        filtered.Single().Id.ShouldBe(created.Id);

        await SendAsync(new DeleteRoleConflictMatrixCommand(created.Id));
        var afterDelete = (await SendAsync(new GetRoleConflictMatrixListQuery(roleB.Id))).Data!;
        afterDelete.ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateRole_WithInvalidCommand_ThrowsValidationException()
    {
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new CreateRoleCommand(Guid.Empty, "", "", "")));
    }
}
