namespace Void.Message.Dto.Security;

public sealed record UserRolesResultDto(
    IReadOnlyList<UserRoleDto> UserRoles,
    IReadOnlyList<RoleDto> Roles);
