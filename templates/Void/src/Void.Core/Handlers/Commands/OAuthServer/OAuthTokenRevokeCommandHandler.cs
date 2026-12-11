using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class OAuthTokenRevokeCommandHandler(IOAuthServerService oauthServerService)
    : ICommandHandler<OAuthTokenRevokeCommand, Unit>
{
    public async ValueTask<Unit> Handle(
        OAuthTokenRevokeCommand command, CancellationToken cancellationToken)
    {
        await oauthServerService.RevokeTokenAsync(command, cancellationToken);

        return Unit.Value;
    }
}
