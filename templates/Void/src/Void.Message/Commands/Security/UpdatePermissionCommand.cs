using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UpdatePermissionCommand(
    Guid Id,
    Guid ParentId,
    PermissionType Type,
    string Code,
    string Name,
    string Description,
    int Sequence,
    SecurityStatus Status)
    : ICommand<VoidResponse<PermissionDto>>;
