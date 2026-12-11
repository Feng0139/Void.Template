using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthRegisterCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthRegisterCommand, VoidResponse<UserAccountDto>>
{
    public async ValueTask<VoidResponse<UserAccountDto>> Handle(
        OAuthRegisterCommand command, CancellationToken cancellationToken)
    {
        var account = await oauthService.RegisterAsync(command, cancellationToken);

        return VoidResponse<UserAccountDto>.Ok(account);
    }
}
