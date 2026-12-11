using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthExchangeCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthExchangeCommand, VoidResponse<AuthTokenDto>>
{
    public async ValueTask<VoidResponse<AuthTokenDto>> Handle(
        OAuthExchangeCommand command, CancellationToken cancellationToken)
    {
        var token = await oauthService.ExchangeAsync(command.Code, cancellationToken);

        return VoidResponse<AuthTokenDto>.Ok(token);
    }
}
