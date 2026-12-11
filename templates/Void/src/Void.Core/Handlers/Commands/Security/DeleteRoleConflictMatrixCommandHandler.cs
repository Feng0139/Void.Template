using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class DeleteRoleConflictMatrixCommandHandler(IRoleService roleService)
    : ICommandHandler<DeleteRoleConflictMatrixCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DeleteRoleConflictMatrixCommand command, CancellationToken cancellationToken)
    {
        await roleService.DeleteConflictMatrixAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
