using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Security;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.Security;
using Void.Message.Constants.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Requests.Security;

namespace Void.IntegrationTest.Services.Security;

public sealed class SecurityAuthorizationFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task GetCurrentUserPermissions_ReturnsOnlyActiveEnabledRolesPermissionsAndMenus()
    {
        await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");

        var enabledRole = await this.CreateRoleAsync("enabled_role", status: SecurityStatus.Enabled);
        var disabledRole = await this.CreateRoleAsync("disabled_role", status: SecurityStatus.Disabled);
        var expiredRole = await this.CreateRoleAsync("expired_role", status: SecurityStatus.Enabled);

        var enabledPerm = await this.CreatePermissionAsync("perm:enabled", status: SecurityStatus.Enabled);
        var disabledPerm = await this.CreatePermissionAsync("perm:disabled", status: SecurityStatus.Disabled);
        var otherPerm = await this.CreatePermissionAsync("perm:other", status: SecurityStatus.Enabled);

        var enabledMenu = await this.CreateMenuAsync("Enabled Menu", "/enabled", status: SecurityStatus.Enabled);
        var disabledMenu = await this.CreateMenuAsync("Disabled Menu", "/disabled", status: SecurityStatus.Disabled);

        await SendAsync(new ReplaceRolePermissionsCommand(enabledRole.Id, [enabledPerm.Id, disabledPerm.Id]));
        await SendAsync(new ReplaceRolePermissionsCommand(disabledRole.Id, [otherPerm.Id]));
        await SendAsync(new ReplaceRolePermissionsCommand(expiredRole.Id, [otherPerm.Id]));
        await SendAsync(new ReplacePermissionMenusCommand(enabledPerm.Id, [enabledMenu.Id, disabledMenu.Id]));

        await SendAsync(new AssignRolesToUserCommand(bob.Id, [enabledRole.Id, disabledRole.Id], DateTimeOffset.UtcNow.AddHours(2)));
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [expiredRole.Id], DateTimeOffset.UtcNow.AddMinutes(-5)));

        var result = (await SendAsync(new GetCurrentUserPermissionsQuery(), SecurityUtil.AsUser(bob.Id, bob.UserName))).Data!;

        result.Roles.Select(r => r.Id).ShouldBe([enabledRole.Id]);
        result.Permissions.Select(p => p.Id).ShouldBe([enabledPerm.Id]);
        result.Menus.Select(m => m.Id).ShouldBe([enabledMenu.Id]);
    }

    [Fact]
    public async Task GetCurrentUserPermissions_MergesDeadlinesAcrossMultipleRoles_LongestAndPermanentWin()
    {
        await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");

        var shortRole = await this.CreateRoleAsync("short_role");
        var longRole = await this.CreateRoleAsync("long_role");
        var permanentRole = await this.CreateRoleAsync("perm_role");
        var perm = await this.CreatePermissionAsync("shared:perm");
        var menu = await this.CreateMenuAsync("Shared Menu", "/shared");

        await SendAsync(new ReplaceRolePermissionsCommand(shortRole.Id, [perm.Id]));
        await SendAsync(new ReplaceRolePermissionsCommand(longRole.Id, [perm.Id]));
        await SendAsync(new ReplaceRolePermissionsCommand(permanentRole.Id, [perm.Id]));
        await SendAsync(new ReplacePermissionMenusCommand(perm.Id, [menu.Id]));

        var t1 = DateTimeOffset.UtcNow.AddHours(1);
        var t2 = DateTimeOffset.UtcNow.AddHours(5);
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [shortRole.Id], t1));
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [longRole.Id], t2));

        var bounded = (await SendAsync(new GetCurrentUserPermissionsQuery(), SecurityUtil.AsUser(bob.Id, bob.UserName))).Data!;
        bounded.Permissions.Single().Deadline.ShouldNotBeNull();
        Math.Abs((bounded.Permissions.Single().Deadline!.Value - t2).TotalSeconds).ShouldBeLessThan(1);
        Math.Abs((bounded.Menus.Single().Deadline!.Value - t2).TotalSeconds).ShouldBeLessThan(1);

        // Adding a permanent role upgrades merged deadline to null (permanent)
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [permanentRole.Id], Deadline: null));
        var permanent = (await SendAsync(new GetCurrentUserPermissionsQuery(), SecurityUtil.AsUser(bob.Id, bob.UserName))).Data!;
        permanent.Permissions.Single().Deadline.ShouldBeNull();
        permanent.Menus.Single().Deadline.ShouldBeNull();
    }

    [Fact]
    public async Task GetCurrentUserPermissions_WithSuperAdmin_ReturnsAllEnabledPermissionsAndMenus()
    {
        var alice = await this.RegisterAccountAsync("alice");
        var enabledPerm = await this.CreatePermissionAsync("p:on", status: SecurityStatus.Enabled);
        var disabledPerm = await this.CreatePermissionAsync("p:off", status: SecurityStatus.Disabled);
        var enabledMenu = await this.CreateMenuAsync("On", "/on", status: SecurityStatus.Enabled);
        var disabledMenu = await this.CreateMenuAsync("Off", "/off", status: SecurityStatus.Disabled);

        var result = (await SendAsync(new GetCurrentUserPermissionsQuery(), SecurityUtil.AsUser(alice.Id, alice.UserName))).Data!;

        result.Permissions.ShouldContain(p => p.Id == enabledPerm.Id);
        result.Permissions.ShouldNotContain(p => p.Id == disabledPerm.Id);
        result.Menus.ShouldContain(m => m.Id == enabledMenu.Id);
        result.Menus.ShouldNotContain(m => m.Id == disabledMenu.Id);
    }

    [Fact]
    public async Task VerifyPermissionEndpoint_EnforcesRouteTemplateMethodDeadlineAndStatus()
    {
        var alice = await this.RegisterAccountAsync("alice");
        var bob = await this.RegisterAccountAsync("bob");

        var role = await this.CreateRoleAsync("orders_reader");
        var perm = await this.CreatePermissionAsync("orders:get");
        await SendAsync(new ReplaceRolePermissionsCommand(role.Id, [perm.Id]));
        await SendAsync(new ReplacePermissionEndpointsCommand(perm.Id, [
            new PermissionEndpointItem("/api/orders/{id:guid}", "GET")
        ]));

        // Before role assignment -> denied
        await Run<ISecurityService>(async service =>
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/orders/{id:guid}", "/api/orders/abc", "GET", TestCancellationToken)).ShouldBeFalse());

        // With future deadline -> allowed for matching route + method, denied for wrong method/path
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [role.Id], DateTimeOffset.UtcNow.AddHours(1)));
        await Run<ISecurityService>(async service =>
        {
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/orders/{id:guid}", "/api/orders/abc", "GET", TestCancellationToken)).ShouldBeTrue();
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/orders/{id:guid}", "/api/orders/abc", "DELETE", TestCancellationToken)).ShouldBeFalse();
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/users", "/api/users", "GET", TestCancellationToken)).ShouldBeFalse();
        });

        // Disabled permission -> denied
        await SendAsync(new UpdatePermissionCommand(
            perm.Id, Guid.Empty, PermissionType.Api, perm.Code, perm.Name, perm.Description, 0, SecurityStatus.Disabled));
        await Run<ISecurityService>(async service =>
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/orders/{id:guid}", "/api/orders/abc", "GET", TestCancellationToken)).ShouldBeFalse());

        // Re-enable permission, then expire role -> denied
        await SendAsync(new UpdatePermissionCommand(
            perm.Id, Guid.Empty, PermissionType.Api, perm.Code, perm.Name, perm.Description, 0, SecurityStatus.Enabled));
        await SendAsync(new UpdateUserRoleDeadlineCommand(bob.Id, role.Id, DateTimeOffset.UtcNow.AddMinutes(-1)));
        await Run<ISecurityService>(async service =>
            (await service.VerifyPermissionEndpointAsync(
                bob.Id, "api/orders/{id:guid}", "/api/orders/abc", "GET", TestCancellationToken)).ShouldBeFalse());

        // SuperAdmin always allowed
        await Run<ISecurityService>(async service =>
            (await service.VerifyPermissionEndpointAsync(
                alice.Id, "api/anything", "/api/anything", "DELETE", TestCancellationToken)).ShouldBeTrue());
    }

    [Fact]
    public async Task RegisterAndListServiceEndpoints_PersistsReplacesAndFiltersByServiceName()
    {
        await SendAsync(new RegisterServiceEndpointsCommand("order-service", [
            new ServiceEndpointItem("Orders", "/api/orders", "GET", "Orders.List"),
            new ServiceEndpointItem("Orders", "/api/orders/{id:guid}", "DELETE", "Orders.Delete")
        ]));

        await SendAsync(new RegisterServiceEndpointsCommand("inventory-service", [
            new ServiceEndpointItem("Stock", "/api/items", "GET", "Stock.List")
        ]));

        var all = (await SendAsync(new GetEndpointListQuery())).Data!;
        all.Count.ShouldBe(3);

        var orderOnly = (await SendAsync(new GetEndpointListQuery("ORDER-SERVICE"))).Data!;
        orderOnly.Count.ShouldBe(2);
        orderOnly.All(e => e.ServiceName == "order-service").ShouldBeTrue();

        // Re-registering replaces stale catalog entries for that service without touching other services.
        await SendAsync(new RegisterServiceEndpointsCommand("order-service", [
            new ServiceEndpointItem("Orders", "/api/orders", "GET", "Orders.ListV2")
        ]));

        var refreshedOrders = (await SendAsync(new GetEndpointListQuery("order-service"))).Data!;
        refreshedOrders.Count.ShouldBe(1);
        refreshedOrders[0].Description.ShouldBe("Orders.ListV2");

        var inventoryAfter = (await SendAsync(new GetEndpointListQuery("inventory-service"))).Data!;
        inventoryAfter.Count.ShouldBe(1);
    }

    [Fact]
    public async Task GetUserEndpointSnapshotQuery_IsolatesEndpointsByServiceNameAndFlagsSuperAdmin()
    {
        var superAdmin = await this.RegisterAccountAsync("admin");
        var bob = await this.RegisterAccountAsync("bob");

        var orderRole = await this.CreateRoleAsync("order_viewer");
        var orderPerm = await this.CreatePermissionAsync("orders:items:read");
        await SendAsync(new ReplaceRolePermissionsCommand(orderRole.Id, [orderPerm.Id]));
        await SendAsync(new ReplacePermissionEndpointsCommand(orderPerm.Id, [
            new PermissionEndpointItem("/api/items", "GET", "order-service")
        ]));
        await SendAsync(new AssignRolesToUserCommand(bob.Id, [orderRole.Id]));

        // Bob has GET /api/items on order-service, NOT on inventory-service.
        var orderSnapshot = (await SendAsync(new GetUserEndpointSnapshotQuery(bob.Id, "order-service"))).Data!;
        orderSnapshot.IsSuperAdmin.ShouldBeFalse();
        orderSnapshot.ServiceName.ShouldBe("order-service");
        orderSnapshot.Endpoints.Count.ShouldBe(1);
        orderSnapshot.Endpoints[0].Endpoint.ShouldBe("/api/items");
        orderSnapshot.Endpoints[0].Method.ShouldBe("GET");

        var inventorySnapshot = (await SendAsync(new GetUserEndpointSnapshotQuery(bob.Id, "inventory-service"))).Data!;
        inventorySnapshot.IsSuperAdmin.ShouldBeFalse();
        inventorySnapshot.ServiceName.ShouldBe("inventory-service");
        inventorySnapshot.Endpoints.ShouldBeEmpty();

        // SuperAdmin gets IsSuperAdmin = true for any service.
        var adminSnapshot = (await SendAsync(new GetUserEndpointSnapshotQuery(superAdmin.Id, "inventory-service"))).Data!;
        adminSnapshot.IsSuperAdmin.ShouldBeTrue();
        adminSnapshot.ServiceName.ShouldBe("inventory-service");
    }

    [Fact]
    public async Task VerifySystemApiKeyEndpoint_EnforcesRolesDeadlineKeyStatusAndSuperAdminRestriction()
    {
        var keyId = Guid.NewGuid();
        await RunWithUnitOfWork<IRepository<SystemApiKey>>(async repo =>
        {
            await repo.InsertAsync(new SystemApiKey
            {
                Id = keyId,
                Name = "void-bot",
                KeyHash = $"hash-{keyId:N}"
            }, TestCancellationToken);
        });

        var role = await this.CreateRoleAsync("bot_internal_sync");
        var perm = await this.CreatePermissionAsync("security:internal:endpoints");
        await SendAsync(new ReplaceRolePermissionsCommand(role.Id, [perm.Id]));
        await SendAsync(new ReplacePermissionEndpointsCommand(perm.Id, [
            new PermissionEndpointItem("/api/security/internal/endpoints", "PUT")
        ]));

        // SuperAdmin cannot be assigned to a SystemApiKey.
        var superAdminEx = await Should.ThrowAsync<ForbiddenException>(() =>
            SendAsync(new AssignRolesToSystemApiKeyCommand(keyId, [RoleConstants.SuperAdminId])));
        superAdminEx.ErrorCode.ShouldBe("RBAC_SYSTEM_API_KEY_SUPERADMIN_FORBIDDEN");

        // Before role assignment -> denied.
        await Run<ISecurityService>(async service =>
            (await service.VerifySystemApiKeyEndpointAsync(
                keyId, "api/security/internal/endpoints", "/api/security/internal/endpoints", "PUT", TestCancellationToken))
            .ShouldBeFalse());

        // Assign role with future deadline -> allowed for bound endpoint, denied for others.
        await SendAsync(new AssignRolesToSystemApiKeyCommand(keyId, [role.Id], DateTimeOffset.UtcNow.AddHours(1)));
        var assigned = (await SendAsync(new GetRolesBySystemApiKeyIdQuery(keyId))).Data!;
        assigned.Roles.Select(r => r.Id).ShouldBe([role.Id]);

        await Run<ISecurityService>(async service =>
        {
            (await service.VerifySystemApiKeyEndpointAsync(
                keyId, "api/security/internal/endpoints", "/api/security/internal/endpoints", "PUT", TestCancellationToken))
            .ShouldBeTrue();
            (await service.VerifySystemApiKeyEndpointAsync(
                keyId, "api/security/roles", "/api/security/roles", "DELETE", TestCancellationToken))
            .ShouldBeFalse();
        });

        // Expired deadline -> denied.
        await SendAsync(new UpdateSystemApiKeyRoleDeadlineCommand(keyId, role.Id, DateTimeOffset.UtcNow.AddMinutes(-1)));
        await Run<ISecurityService>(async service =>
            (await service.VerifySystemApiKeyEndpointAsync(
                keyId, "api/security/internal/endpoints", "/api/security/internal/endpoints", "PUT", TestCancellationToken))
            .ShouldBeFalse());

        // Re-enable permanently, then revoke key -> denied.
        await SendAsync(new UpdateSystemApiKeyRoleDeadlineCommand(keyId, role.Id, null));
        await RunWithUnitOfWork<IRepository<SystemApiKey>>(async repo =>
        {
            var key = await repo.SingleOrDefaultAsync(item => item.Id == keyId, TestCancellationToken);
            key!.RevokedAt = DateTimeOffset.UtcNow;
        });
        await Run<ISecurityService>(async service =>
            (await service.VerifySystemApiKeyEndpointAsync(
                keyId, "api/security/internal/endpoints", "/api/security/internal/endpoints", "PUT", TestCancellationToken))
            .ShouldBeFalse());

        // Deleting role cascade cleans up SystemApiKeyRole assignments.
        await SendAsync(new DeleteRoleCascadeCommand(role.Id));
        await Run<IRepository<SystemApiKeyRole>>(async repo =>
            (await repo.AnyAsync(item => item.SystemApiKeyId == keyId, TestCancellationToken)).ShouldBeFalse());
    }
}
