using Void.Message.Enum.Security;

namespace Void.Message.Dto.Security;

public sealed record PermissionTreeNodeDto(
    Guid Id,
    Guid ParentId,
    PermissionType Type,
    string Code,
    string Name,
    string Description,
    int Sequence,
    SecurityStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PermissionTreeNodeDto> Children);
