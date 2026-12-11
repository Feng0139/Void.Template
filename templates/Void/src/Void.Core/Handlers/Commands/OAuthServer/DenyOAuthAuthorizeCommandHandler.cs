using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class DenyOAuthAuthorizeCommandHandler(IOAuthServerService oauthServerService)
    : ICommandHandler<DenyOAuthAuthorizeCommand, VoidResponse<OAuthAuthorizeDecisionResultDto>>
{
    public async ValueTask<VoidResponse<OAuthAuthorizeDecisionResultDto>> Handle(
        DenyOAuthAuthorizeCommand command, CancellationToken cancellationToken)
    {
        var result = await oauthServerService.DenyAuthorizeAsync(command, cancellationToken);

        return VoidResponse<OAuthAuthorizeDecisionResultDto>.Ok(result);
    }
}
