using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class ReplacePermissionMenusCommandHandler(IPermissionService permissionService)
    : ICommandHandler<ReplacePermissionMenusCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ReplacePermissionMenusCommand command, CancellationToken cancellationToken)
    {
        await permissionService.ReplacePermissionMenusAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
