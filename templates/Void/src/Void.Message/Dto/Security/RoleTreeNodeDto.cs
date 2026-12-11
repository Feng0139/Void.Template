using Void.Message.Enum.Security;

namespace Void.Message.Dto.Security;

public sealed record RoleTreeNodeDto(
    Guid Id,
    Guid ParentId,
    string Code,
    string Name,
    string Description,
    int Sequence,
    SecurityStatus Status,
    bool IsBuiltIn,
    DateTimeOffset CreatedAt,
    IReadOnlyList<RoleTreeNodeDto> Children);
