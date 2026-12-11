using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record AddRoleConflictMatrixCommand(Guid RoleAId, Guid RoleBId)
    : ICommand<VoidResponse<RoleConflictMatrixDto>>;
