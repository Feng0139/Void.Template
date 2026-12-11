using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class AddRoleConflictMatrixCommandHandler(IRoleService roleService)
    : ICommandHandler<AddRoleConflictMatrixCommand, VoidResponse<RoleConflictMatrixDto>>
{
    public async ValueTask<VoidResponse<RoleConflictMatrixDto>> Handle(
        AddRoleConflictMatrixCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<RoleConflictMatrixDto>.Ok(await roleService.AddConflictMatrixAsync(command, cancellationToken));
    }
}
