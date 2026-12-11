using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class LogoutCommandHandler(IAuthenticationService authenticationService)
    : ICommandHandler<LogoutCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        LogoutCommand command, CancellationToken cancellationToken)
    {
        await authenticationService.LogoutAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
