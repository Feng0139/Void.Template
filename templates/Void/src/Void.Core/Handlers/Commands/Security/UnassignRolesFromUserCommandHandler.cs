using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UnassignRolesFromUserCommandHandler(IUserRoleService userRoleService)
    : ICommandHandler<UnassignRolesFromUserCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        UnassignRolesFromUserCommand command, CancellationToken cancellationToken)
    {
        await userRoleService.UnassignRolesFromUserAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
