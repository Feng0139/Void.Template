using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class LoginCommandHandler(IAuthenticationService authenticationService)
    : ICommandHandler<LoginCommand, VoidResponse<AuthTokenDto>>
{
    public async ValueTask<VoidResponse<AuthTokenDto>> Handle(
        LoginCommand command, CancellationToken cancellationToken)
    {
        var token = await authenticationService.LoginAsync(command, cancellationToken);

        return VoidResponse<AuthTokenDto>.Ok(token);
    }
}
