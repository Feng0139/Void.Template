using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class DeletePermissionCascadeCommandHandler(IPermissionService permissionService)
    : ICommandHandler<DeletePermissionCascadeCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DeletePermissionCascadeCommand command, CancellationToken cancellationToken)
    {
        await permissionService.DeleteCascadeAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
