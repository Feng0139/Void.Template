using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UpdateUserRoleDeadlineCommandHandler(IUserRoleService userRoleService)
    : ICommandHandler<UpdateUserRoleDeadlineCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        UpdateUserRoleDeadlineCommand command, CancellationToken cancellationToken)
    {
        await userRoleService.UpdateUserRoleDeadlineAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
