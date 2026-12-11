using Void.Message.Enum.Security;

namespace Void.Message.Dto.Security;

public sealed record MenuTreeNodeDto(
    Guid Id,
    Guid ParentId,
    MenuType Type,
    string Name,
    string Description,
    string Path,
    string Icon,
    int Sequence,
    SecurityStatus Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<MenuTreeNodeDto> Children);
