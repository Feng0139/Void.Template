using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class AssignRolesToSystemApiKeyCommandHandler(ISystemApiKeyRoleService systemApiKeyRoleService)
    : ICommandHandler<AssignRolesToSystemApiKeyCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        AssignRolesToSystemApiKeyCommand command, CancellationToken cancellationToken)
    {
        await systemApiKeyRoleService.AssignRolesToSystemApiKeyAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
