using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class RevokeAccountApiKeyCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<RevokeAccountApiKeyCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        RevokeAccountApiKeyCommand command, CancellationToken cancellationToken)
    {
        await accountManagementService.RevokeAccountApiKeyAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
