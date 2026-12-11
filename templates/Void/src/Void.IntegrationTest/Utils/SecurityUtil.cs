using DryIoc;
using Void.Core.Services.Identity;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;

namespace Void.IntegrationTest.Utils;

public static class SecurityUtil
{
    public static Action<IContainer> AsUser(Guid userId, string userName, IReadOnlyList<string>? scopes = null)
    {
        return container => container.RegisterInstance<ICurrentUser>(
            new IntegrationTestUser
            {
                Id = userId,
                UserName = userName,
                Scopes = scopes ?? [],
                IsAuthenticated = true
            },
            IfAlreadyRegistered.Replace);
    }

    public static async Task<RoleDto> CreateRoleAsync(
        this IntegrationTestBase test,
        string code,
        string? name = null,
        Guid? parentId = null,
        SecurityStatus status = SecurityStatus.Enabled,
        int sequence = 0)
    {
        var response = await test.SendAsync(new CreateRoleCommand(
            parentId ?? Guid.Empty,
            code,
            name ?? code,
            $"{code} description",
            sequence,
            status));

        return response.Data!;
    }

    public static async Task<PermissionDto> CreatePermissionAsync(
        this IntegrationTestBase test,
        string code,
        PermissionType type = PermissionType.Api,
        Guid? parentId = null,
        SecurityStatus status = SecurityStatus.Enabled,
        int sequence = 0)
    {
        var response = await test.SendAsync(new CreatePermissionCommand(
            parentId ?? Guid.Empty,
            type,
            code,
            code,
            $"{code} description",
            sequence,
            status));

        return response.Data!;
    }

    public static async Task<MenuDto> CreateMenuAsync(
        this IntegrationTestBase test,
        string name,
        string path,
        MenuType type = MenuType.Menu,
        Guid? parentId = null,
        SecurityStatus status = SecurityStatus.Enabled,
        int sequence = 0)
    {
        var response = await test.SendAsync(new CreateMenuCommand(
            parentId ?? Guid.Empty,
            type,
            name,
            $"{name} description",
            path,
            "icon",
            sequence,
            status));

        return response.Data!;
    }
}
