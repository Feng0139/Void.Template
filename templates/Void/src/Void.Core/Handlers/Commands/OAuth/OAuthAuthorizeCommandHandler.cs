using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthAuthorizeCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthAuthorizeCommand, VoidResponse<OAuthAuthorizationResult>>
{
    public async ValueTask<VoidResponse<OAuthAuthorizationResult>> Handle(
        OAuthAuthorizeCommand command, CancellationToken cancellationToken)
    {
        var result = await oauthService.AuthorizeAsync(command.Provider, command.Flow, cancellationToken);

        return VoidResponse<OAuthAuthorizationResult>.Ok(result);
    }
}
