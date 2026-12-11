using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class ReplaceUserRolesCommandHandler(IUserRoleService userRoleService)
    : ICommandHandler<ReplaceUserRolesCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ReplaceUserRolesCommand command, CancellationToken cancellationToken)
    {
        await userRoleService.ReplaceUserRolesAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
