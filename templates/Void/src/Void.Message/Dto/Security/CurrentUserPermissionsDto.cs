namespace Void.Message.Dto.Security;

public sealed record CurrentUserPermissionsDto(
    IReadOnlyList<AuthorizedRoleDto> Roles,
    IReadOnlyList<AuthorizedPermissionDto> Permissions,
    IReadOnlyList<AuthorizedMenuDto> Menus);
