using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class ReplacePermissionEndpointsCommandHandler(IPermissionService permissionService)
    : ICommandHandler<ReplacePermissionEndpointsCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ReplacePermissionEndpointsCommand command, CancellationToken cancellationToken)
    {
        await permissionService.ReplacePermissionEndpointsAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
