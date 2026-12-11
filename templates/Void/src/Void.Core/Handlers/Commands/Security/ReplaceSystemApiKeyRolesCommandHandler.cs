using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class ReplaceSystemApiKeyRolesCommandHandler(ISystemApiKeyRoleService systemApiKeyRoleService)
    : ICommandHandler<ReplaceSystemApiKeyRolesCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ReplaceSystemApiKeyRolesCommand command, CancellationToken cancellationToken)
    {
        await systemApiKeyRoleService.ReplaceSystemApiKeyRolesAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
