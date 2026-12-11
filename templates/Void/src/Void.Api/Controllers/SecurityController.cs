using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.Authentication;
using Void.Api.Filters;
using Void.Api.OpenApi;
using Void.Message.Attributes;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/security")]
[Authorize]
[Security]
[OpenApiTagOrder(7)]
public sealed class SecurityController(IMediator mediator) : ControllerBase
{
    [HttpGet("me/permissions")]
    [SkipPermissionCheck]
    public async Task<ActionResult<VoidResponse<CurrentUserPermissionsDto>>> GetMyPermissions(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetCurrentUserPermissionsQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpGet("endpoints")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<EndpointDto>>>> GetEndpoints(
        [FromQuery] string? serviceName, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetEndpointListQuery(serviceName), cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // Internal Microservice Integration (System API Key only)
    // -------------------------------------------------------------------------

    [HttpPut("internal/endpoints")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
    public async Task<ActionResult<VoidResponse>> RegisterServiceEndpoints(
        [FromBody] RegisterServiceEndpointsCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpGet("internal/users/{accountId:guid}/endpoints")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
    public async Task<ActionResult<VoidResponse<UserEndpointAccessSnapshotDto>>> GetUserEndpointSnapshot(
        Guid accountId, [FromQuery] string serviceName, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new GetUserEndpointSnapshotQuery(accountId, serviceName), cancellationToken);

        return Ok(response);
    }

    [HttpGet("internal/system-api-keys/{systemApiKeyId:guid}/endpoints")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
    public async Task<ActionResult<VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>>> GetSystemApiKeyEndpointSnapshot(
        Guid systemApiKeyId, [FromQuery] string serviceName, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new GetSystemApiKeyEndpointSnapshotQuery(systemApiKeyId, serviceName), cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // Roles & Conflict Matrix
    // -------------------------------------------------------------------------

    [HttpGet("roles")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<RoleDto>>>> GetRoles(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRoleListQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("roles/tree")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<RoleTreeNodeDto>>>> GetRoleTree(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRoleTreeQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("roles/{id:guid}")]
    public async Task<ActionResult<VoidResponse<RoleDto>>> GetRoleById(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRoleByIdQuery(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost("roles")]
    public async Task<ActionResult<VoidResponse<RoleDto>>> CreateRole(
        [FromBody] CreateRoleCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPut("roles/{id:guid}")]
    public async Task<ActionResult<VoidResponse<RoleDto>>> UpdateRole(
        Guid id, [FromBody] UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { Id = id }, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("roles/{id:guid}")]
    public async Task<ActionResult<VoidResponse>> DeleteRole(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeleteRoleCascadeCommand(id), cancellationToken);

        return Ok(response);
    }

    [HttpGet("roles/conflicts")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<RoleConflictMatrixDto>>>> GetRoleConflicts(
        [FromQuery] Guid? roleId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRoleConflictMatrixListQuery(roleId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("roles/conflicts")]
    public async Task<ActionResult<VoidResponse<RoleConflictMatrixDto>>> AddRoleConflict(
        [FromBody] AddRoleConflictMatrixCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("roles/conflicts/{id:guid}")]
    public async Task<ActionResult<VoidResponse>> DeleteRoleConflict(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeleteRoleConflictMatrixCommand(id), cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // User Roles
    // -------------------------------------------------------------------------

    [HttpGet("users/{accountId:guid}/roles")]
    public async Task<ActionResult<VoidResponse<UserRolesResultDto>>> GetUserRoles(
        Guid accountId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRolesByUserIdQuery(accountId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("users/{accountId:guid}/roles/assign")]
    public async Task<ActionResult<VoidResponse>> AssignUserRoles(
        Guid accountId, [FromBody] AssignRolesToUserCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { AccountId = accountId }, cancellationToken);

        return Ok(response);
    }

    [HttpPost("users/{accountId:guid}/roles/unassign")]
    public async Task<ActionResult<VoidResponse>> UnassignUserRoles(
        Guid accountId, [FromBody] UnassignRolesFromUserCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { AccountId = accountId }, cancellationToken);

        return Ok(response);
    }

    [HttpPut("users/{accountId:guid}/roles")]
    public async Task<ActionResult<VoidResponse>> ReplaceUserRoles(
        Guid accountId, [FromBody] ReplaceUserRolesCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { AccountId = accountId }, cancellationToken);

        return Ok(response);
    }

    [HttpPut("users/{accountId:guid}/roles/{roleId:guid}/deadline")]
    public async Task<ActionResult<VoidResponse>> UpdateUserRoleDeadline(
        Guid accountId, Guid roleId, [FromBody] UpdateUserRoleDeadlineCommand command,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            command with { AccountId = accountId, RoleId = roleId }, cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // System API Key Roles
    // -------------------------------------------------------------------------

    [HttpGet("system-api-keys/{systemApiKeyId:guid}/roles")]
    public async Task<ActionResult<VoidResponse<SystemApiKeyRolesResultDto>>> GetSystemApiKeyRoles(
        Guid systemApiKeyId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetRolesBySystemApiKeyIdQuery(systemApiKeyId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("system-api-keys/{systemApiKeyId:guid}/roles/assign")]
    public async Task<ActionResult<VoidResponse>> AssignSystemApiKeyRoles(
        Guid systemApiKeyId, [FromBody] AssignRolesToSystemApiKeyCommand command,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { SystemApiKeyId = systemApiKeyId }, cancellationToken);

        return Ok(response);
    }

    [HttpPost("system-api-keys/{systemApiKeyId:guid}/roles/unassign")]
    public async Task<ActionResult<VoidResponse>> UnassignSystemApiKeyRoles(
        Guid systemApiKeyId, [FromBody] UnassignRolesFromSystemApiKeyCommand command,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { SystemApiKeyId = systemApiKeyId }, cancellationToken);

        return Ok(response);
    }

    [HttpPut("system-api-keys/{systemApiKeyId:guid}/roles")]
    public async Task<ActionResult<VoidResponse>> ReplaceSystemApiKeyRoles(
        Guid systemApiKeyId, [FromBody] ReplaceSystemApiKeyRolesCommand command,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { SystemApiKeyId = systemApiKeyId }, cancellationToken);

        return Ok(response);
    }

    [HttpPut("system-api-keys/{systemApiKeyId:guid}/roles/{roleId:guid}/deadline")]
    public async Task<ActionResult<VoidResponse>> UpdateSystemApiKeyRoleDeadline(
        Guid systemApiKeyId, Guid roleId, [FromBody] UpdateSystemApiKeyRoleDeadlineCommand command,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            command with { SystemApiKeyId = systemApiKeyId, RoleId = roleId }, cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // Permissions & Bindings
    // -------------------------------------------------------------------------

    [HttpGet("permissions")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<PermissionDto>>>> GetPermissions(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetPermissionListQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("permissions/tree")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<PermissionTreeNodeDto>>>> GetPermissionTree(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetPermissionTreeQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("permissions/{id:guid}")]
    public async Task<ActionResult<VoidResponse<PermissionDto>>> GetPermissionById(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetPermissionByIdQuery(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost("permissions")]
    public async Task<ActionResult<VoidResponse<PermissionDto>>> CreatePermission(
        [FromBody] CreatePermissionCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPut("permissions/{id:guid}")]
    public async Task<ActionResult<VoidResponse<PermissionDto>>> UpdatePermission(
        Guid id, [FromBody] UpdatePermissionCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { Id = id }, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("permissions/{id:guid}")]
    public async Task<ActionResult<VoidResponse>> DeletePermission(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeletePermissionCascadeCommand(id), cancellationToken);

        return Ok(response);
    }

    [HttpGet("roles/{roleId:guid}/permissions")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<PermissionDto>>>> GetRolePermissions(
        Guid roleId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetPermissionsByRoleIdQuery(roleId), cancellationToken);

        return Ok(response);
    }

    [HttpPut("roles/{roleId:guid}/permissions")]
    public async Task<ActionResult<VoidResponse>> ReplaceRolePermissions(
        Guid roleId, [FromBody] ReplaceRolePermissionsCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { RoleId = roleId }, cancellationToken);

        return Ok(response);
    }

    [HttpGet("permissions/{permissionId:guid}/menus")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<MenuDto>>>> GetPermissionMenus(
        Guid permissionId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMenusByPermissionIdQuery(permissionId), cancellationToken);

        return Ok(response);
    }

    [HttpPut("permissions/{permissionId:guid}/menus")]
    public async Task<ActionResult<VoidResponse>> ReplacePermissionMenus(
        Guid permissionId, [FromBody] ReplacePermissionMenusCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { PermissionId = permissionId }, cancellationToken);

        return Ok(response);
    }

    [HttpGet("permissions/{permissionId:guid}/endpoints")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<PermissionEndpointDto>>>> GetPermissionEndpoints(
        Guid permissionId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetEndpointsByPermissionIdQuery(permissionId), cancellationToken);

        return Ok(response);
    }

    [HttpPut("permissions/{permissionId:guid}/endpoints")]
    public async Task<ActionResult<VoidResponse>> ReplacePermissionEndpoints(
        Guid permissionId, [FromBody] ReplacePermissionEndpointsCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { PermissionId = permissionId }, cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // Menus
    // -------------------------------------------------------------------------

    [HttpGet("menus")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<MenuDto>>>> GetMenus(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMenuListQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("menus/tree")]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<MenuTreeNodeDto>>>> GetMenuTree(
        [FromQuery] SecurityStatus? status, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMenuTreeQuery(status), cancellationToken);

        return Ok(response);
    }

    [HttpGet("menus/{id:guid}")]
    public async Task<ActionResult<VoidResponse<MenuDto>>> GetMenuById(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMenuByIdQuery(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost("menus")]
    public async Task<ActionResult<VoidResponse<MenuDto>>> CreateMenu(
        [FromBody] CreateMenuCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPut("menus/{id:guid}")]
    public async Task<ActionResult<VoidResponse<MenuDto>>> UpdateMenu(
        Guid id, [FromBody] UpdateMenuCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { Id = id }, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("menus/{id:guid}")]
    public async Task<ActionResult<VoidResponse>> DeleteMenu(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeleteMenuCascadeCommand(id), cancellationToken);

        return Ok(response);
    }
}
