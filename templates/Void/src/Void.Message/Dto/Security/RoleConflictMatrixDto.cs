namespace Void.Message.Dto.Security;

public sealed record RoleConflictMatrixDto(
    Guid Id,
    Guid RoleAId,
    Guid RoleBId,
    DateTimeOffset CreatedAt);
