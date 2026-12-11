namespace Void.Message.Dto.Security;

public sealed record AuthorizedPermissionDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    DateTimeOffset? Deadline);
