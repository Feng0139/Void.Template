using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class OAuthInitiateAuthorizeCommandHandler(IOAuthServerService oauthServerService)
    : IQueryHandler<OAuthInitiateAuthorizeCommand, string>
{
    public async ValueTask<string> Handle(
        OAuthInitiateAuthorizeCommand command, CancellationToken cancellationToken)
    {
        return await oauthServerService.InitiateAuthorizeAsync(command, cancellationToken);
    }
}
