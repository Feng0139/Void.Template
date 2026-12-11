using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class AssignRolesToUserCommandHandler(IUserRoleService userRoleService)
    : ICommandHandler<AssignRolesToUserCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        AssignRolesToUserCommand command, CancellationToken cancellationToken)
    {
        await userRoleService.AssignRolesToUserAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
