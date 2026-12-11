using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Enum.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record CreatePermissionCommand(
    Guid ParentId,
    PermissionType Type,
    string Code,
    string Name,
    string Description,
    int Sequence = 0,
    SecurityStatus Status = SecurityStatus.Enabled)
    : ICommand<VoidResponse<PermissionDto>>;
