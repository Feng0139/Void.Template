using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class RevokeOAuthConsentCommandHandler(IOAuthServerService oauthServerService)
    : ICommandHandler<RevokeOAuthConsentCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        RevokeOAuthConsentCommand command, CancellationToken cancellationToken)
    {
        await oauthServerService.RevokeConsentAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
