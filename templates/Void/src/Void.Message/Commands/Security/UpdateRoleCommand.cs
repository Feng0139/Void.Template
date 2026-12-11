using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UpdateRoleCommand(
    Guid Id,
    Guid ParentId,
    string Code,
    string Name,
    string Description,
    int Sequence,
    SecurityStatus Status)
    : ICommand<VoidResponse<RoleDto>>;
