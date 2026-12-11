namespace Void.Message.Dto.Security;

public sealed record AuthorizedRoleDto(
    Guid Id,
    string Code,
    string Name,
    string Description,
    DateTimeOffset? Deadline);
