using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class DeleteRoleCascadeCommandHandler(IRoleService roleService)
    : ICommandHandler<DeleteRoleCascadeCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DeleteRoleCascadeCommand command, CancellationToken cancellationToken)
    {
        await roleService.DeleteCascadeAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
