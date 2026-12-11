namespace Void.Message.Dto.Security;

public sealed record SystemApiKeyRolesResultDto(
    IReadOnlyList<SystemApiKeyRoleDto> SystemApiKeyRoles,
    IReadOnlyList<RoleDto> Roles);
