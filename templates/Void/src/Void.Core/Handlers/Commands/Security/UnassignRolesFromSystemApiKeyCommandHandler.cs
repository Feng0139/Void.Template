using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UnassignRolesFromSystemApiKeyCommandHandler(ISystemApiKeyRoleService systemApiKeyRoleService)
    : ICommandHandler<UnassignRolesFromSystemApiKeyCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        UnassignRolesFromSystemApiKeyCommand command, CancellationToken cancellationToken)
    {
        await systemApiKeyRoleService.UnassignRolesFromSystemApiKeyAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
