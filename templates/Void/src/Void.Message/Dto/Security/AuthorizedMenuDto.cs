using Void.Message.Enum.Security;

namespace Void.Message.Dto.Security;

public sealed record AuthorizedMenuDto(
    Guid Id,
    Guid ParentId,
    MenuType Type,
    string Name,
    string Description,
    string Path,
    string Icon,
    int Sequence,
    DateTimeOffset? Deadline);
