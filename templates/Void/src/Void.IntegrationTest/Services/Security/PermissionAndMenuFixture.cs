using FluentValidation;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Requests.Security;

namespace Void.IntegrationTest.Services.Security;

public sealed class PermissionAndMenuFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task PermissionCrudAndTree_CreatesUpdatesBuildsTreeAndRejectsCycles()
    {
        var root = await this.CreatePermissionAsync("orders", PermissionType.Category, sequence: 1);
        var child = await this.CreatePermissionAsync("orders:read", PermissionType.Api, parentId: root.Id, sequence: 2);

        var fetched = (await SendAsync(new GetPermissionByIdQuery(child.Id))).Data!;
        fetched.Code.ShouldBe("orders:read");
        fetched.ParentId.ShouldBe(root.Id);

        var updated = (await SendAsync(new UpdatePermissionCommand(
            child.Id, root.Id, PermissionType.Action, "orders:view", "View Orders", "Updated", 5, SecurityStatus.Enabled))).Data!;
        updated.Code.ShouldBe("orders:view");
        updated.Type.ShouldBe(PermissionType.Action);

        var tree = (await SendAsync(new GetPermissionTreeQuery(SecurityStatus.Enabled))).Data!;
        tree.Single(p => p.Id == root.Id).Children.Single().Id.ShouldBe(child.Id);

        var cycleEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new UpdatePermissionCommand(
                root.Id, child.Id, PermissionType.Category, "orders", "Orders", "Cycle", 1, SecurityStatus.Enabled)));
        cycleEx.ErrorCode.ShouldBe("RBAC_HIERARCHY_CYCLE");
    }

    [Fact]
    public async Task CreatePermission_WithDuplicateCodeCaseInsensitive_ThrowsConflict()
    {
        await this.CreatePermissionAsync("users:write");

        var ex = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new CreatePermissionCommand(Guid.Empty, PermissionType.Api, "USERS:WRITE", "Dup", "Dup")));
        ex.ErrorCode.ShouldBe("RBAC_PERMISSION_CODE_EXISTS");
    }

    [Fact]
    public async Task DeletePermissionCascade_RemovesDescendantsAndAllBindings()
    {
        var role = await this.CreateRoleAsync("operator");
        var rootPerm = await this.CreatePermissionAsync("billing", PermissionType.Category);
        var childPerm = await this.CreatePermissionAsync("billing:pay", PermissionType.Api, parentId: rootPerm.Id);
        var menu = await this.CreateMenuAsync("Billing", "/billing");

        await SendAsync(new ReplaceRolePermissionsCommand(role.Id, [childPerm.Id]));
        await SendAsync(new ReplacePermissionMenusCommand(childPerm.Id, [menu.Id]));
        await SendAsync(new ReplacePermissionEndpointsCommand(childPerm.Id, [
            new PermissionEndpointItem("/api/billing/pay", "POST")
        ]));

        await SendAsync(new DeletePermissionCascadeCommand(rootPerm.Id));

        await Run<IRepository<Permission>, IRepository<RolePermission>>(async (permRepo, rpRepo) =>
        {
            (await permRepo.AnyAsync(p => p.Id == rootPerm.Id || p.Id == childPerm.Id, TestCancellationToken)).ShouldBeFalse();
            (await rpRepo.AnyAsync(rp => rp.PermissionId == childPerm.Id, TestCancellationToken)).ShouldBeFalse();
        });

        await Run<IRepository<PermissionMenu>, IRepository<PermissionEndpoint>>(async (pmRepo, peRepo) =>
        {
            (await pmRepo.AnyAsync(pm => pm.PermissionId == childPerm.Id, TestCancellationToken)).ShouldBeFalse();
            (await peRepo.AnyAsync(pe => pe.PermissionId == childPerm.Id, TestCancellationToken)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task MenuCrudTreeAndCascadeDelete_WorksAndRejectsCycles()
    {
        var dir = await this.CreateMenuAsync("System", "/system", MenuType.Directory, sequence: 1);
        var page = await this.CreateMenuAsync("Roles", "/system/roles", MenuType.Menu, parentId: dir.Id, sequence: 2);
        var perm = await this.CreatePermissionAsync("system:roles");
        await SendAsync(new ReplacePermissionMenusCommand(perm.Id, [page.Id]));

        var fetched = (await SendAsync(new GetMenuByIdQuery(page.Id))).Data!;
        fetched.Path.ShouldBe("/system/roles");

        var updated = (await SendAsync(new UpdateMenuCommand(
            page.Id, dir.Id, MenuType.Menu, "Role Management", "Updated", "/system/roles", "shield", 3, SecurityStatus.Enabled))).Data!;
        updated.Name.ShouldBe("Role Management");

        var tree = (await SendAsync(new GetMenuTreeQuery(SecurityStatus.Enabled))).Data!;
        tree.Single(m => m.Id == dir.Id).Children.Single().Id.ShouldBe(page.Id);

        var cycleEx = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new UpdateMenuCommand(
                dir.Id, page.Id, MenuType.Directory, "System", "Cycle", "/system", "folder", 1, SecurityStatus.Enabled)));
        cycleEx.ErrorCode.ShouldBe("RBAC_HIERARCHY_CYCLE");

        await SendAsync(new DeleteMenuCascadeCommand(dir.Id));

        await Run<IRepository<Menu>, IRepository<PermissionMenu>>(async (menuRepo, pmRepo) =>
        {
            (await menuRepo.AnyAsync(m => m.Id == dir.Id || m.Id == page.Id, TestCancellationToken)).ShouldBeFalse();
            (await pmRepo.AnyAsync(pm => pm.MenuId == page.Id, TestCancellationToken)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task ReplaceBindings_RolePermissionsPermissionMenusAndPermissionEndpoints_SyncCorrectly()
    {
        var role = await this.CreateRoleAsync("staff");
        var p1 = await this.CreatePermissionAsync("p1");
        var p2 = await this.CreatePermissionAsync("p2");
        var m1 = await this.CreateMenuAsync("M1", "/m1");
        var m2 = await this.CreateMenuAsync("M2", "/m2");

        // Role -> Permissions replace
        await SendAsync(new ReplaceRolePermissionsCommand(role.Id, [p1.Id]));
        (await SendAsync(new GetPermissionsByRoleIdQuery(role.Id))).Data!.Select(x => x.Id).ShouldBe([p1.Id]);

        await SendAsync(new ReplaceRolePermissionsCommand(role.Id, [p2.Id]));
        (await SendAsync(new GetPermissionsByRoleIdQuery(role.Id))).Data!.Select(x => x.Id).ShouldBe([p2.Id]);

        // Permission -> Menus replace
        await SendAsync(new ReplacePermissionMenusCommand(p2.Id, [m1.Id, m2.Id]));
        (await SendAsync(new GetMenusByPermissionIdQuery(p2.Id))).Data!.Select(x => x.Id).ShouldBe([m1.Id, m2.Id], ignoreOrder: true);

        await SendAsync(new ReplacePermissionMenusCommand(p2.Id, [m2.Id]));
        (await SendAsync(new GetMenusByPermissionIdQuery(p2.Id))).Data!.Select(x => x.Id).ShouldBe([m2.Id]);

        // Permission -> Endpoints replace with normalization & deduplication
        await SendAsync(new ReplacePermissionEndpointsCommand(p2.Id, [
            new PermissionEndpointItem("api/items/{id:guid}/", "get"),
            new PermissionEndpointItem("/API/Items/{id:guid}", "GET"),
            new PermissionEndpointItem("/api/items", "post")
        ]));

        var endpoints = (await SendAsync(new GetEndpointsByPermissionIdQuery(p2.Id))).Data!;
        endpoints.Count.ShouldBe(2);
        endpoints.ShouldContain(e => e.Endpoint == "/api/items/{id:guid}" && e.Method == "GET");
        endpoints.ShouldContain(e => e.Endpoint == "/api/items" && e.Method == "POST");
    }

    [Fact]
    public async Task CreatePermissionMenuAndEndpoints_WithInvalidCommands_ThrowValidationException()
    {
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new CreatePermissionCommand(Guid.Empty, PermissionType.Api, "", "", "")));

        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new CreateMenuCommand(Guid.Empty, MenuType.Menu, "", "", "", "")));

        var perm = await this.CreatePermissionAsync("valid:perm");
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new ReplacePermissionEndpointsCommand(perm.Id, [new PermissionEndpointItem("", "GET")])));
    }
}
