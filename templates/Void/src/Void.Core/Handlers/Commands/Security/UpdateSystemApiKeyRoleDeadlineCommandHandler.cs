using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UpdateSystemApiKeyRoleDeadlineCommandHandler(ISystemApiKeyRoleService systemApiKeyRoleService)
    : ICommandHandler<UpdateSystemApiKeyRoleDeadlineCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        UpdateSystemApiKeyRoleDeadlineCommand command, CancellationToken cancellationToken)
    {
        await systemApiKeyRoleService.UpdateSystemApiKeyRoleDeadlineAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
