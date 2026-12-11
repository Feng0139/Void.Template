using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class UnlinkAccountOAuthCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<UnlinkAccountOAuthCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        UnlinkAccountOAuthCommand command, CancellationToken cancellationToken)
    {
        await accountManagementService.UnlinkAccountOAuthAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
