namespace Void.Message.Dto.Security;

public sealed record SystemApiKeyRoleDto(
    Guid Id,
    Guid SystemApiKeyId,
    Guid RoleId,
    DateTimeOffset? Deadline,
    DateTimeOffset CreatedAt);
