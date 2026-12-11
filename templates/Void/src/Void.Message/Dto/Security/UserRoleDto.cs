namespace Void.Message.Dto.Security;

public sealed record UserRoleDto(
    Guid Id,
    Guid AccountId,
    Guid RoleId,
    DateTimeOffset? Deadline,
    DateTimeOffset CreatedAt);
