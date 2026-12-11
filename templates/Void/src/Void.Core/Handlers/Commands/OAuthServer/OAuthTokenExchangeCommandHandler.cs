using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class OAuthTokenExchangeCommandHandler(IOAuthServerService oauthServerService)
    : ICommandHandler<OAuthTokenExchangeCommand, OAuthTokenResponse>
{
    public async ValueTask<OAuthTokenResponse> Handle(
        OAuthTokenExchangeCommand command, CancellationToken cancellationToken)
    {
        return await oauthServerService.ExchangeTokenAsync(command, cancellationToken);
    }
}
