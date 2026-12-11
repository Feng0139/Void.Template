using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class RefreshTokenCommandHandler(IAuthenticationService authenticationService)
    : ICommandHandler<RefreshTokenCommand, VoidResponse<AuthTokenDto>>
{
    public async ValueTask<VoidResponse<AuthTokenDto>> Handle(
        RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        var token = await authenticationService.RefreshAsync(command, cancellationToken);

        return VoidResponse<AuthTokenDto>.Ok(token);
    }
}
