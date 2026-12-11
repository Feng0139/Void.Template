using Void.Message.Enum.Security;

namespace Void.Message.Dto.Security;

public sealed record PermissionDto(
    Guid Id,
    Guid ParentId,
    PermissionType Type,
    string Code,
    string Name,
    string Description,
    int Sequence,
    SecurityStatus Status,
    DateTimeOffset CreatedAt);
