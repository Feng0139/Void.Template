using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class ReplaceRolePermissionsCommandHandler(IPermissionService permissionService)
    : ICommandHandler<ReplaceRolePermissionsCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ReplaceRolePermissionsCommand command, CancellationToken cancellationToken)
    {
        await permissionService.ReplaceRolePermissionsAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
