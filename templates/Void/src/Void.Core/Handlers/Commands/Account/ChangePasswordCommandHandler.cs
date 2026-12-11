using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class ChangePasswordCommandHandler(IAccountService accountService)
    : ICommandHandler<ChangePasswordCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        await accountService.ChangePasswordAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
