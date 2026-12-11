using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class ApproveOAuthAuthorizeCommandHandler(IOAuthServerService oauthServerService)
    : ICommandHandler<ApproveOAuthAuthorizeCommand, VoidResponse<OAuthAuthorizeDecisionResultDto>>
{
    public async ValueTask<VoidResponse<OAuthAuthorizeDecisionResultDto>> Handle(
        ApproveOAuthAuthorizeCommand command, CancellationToken cancellationToken)
    {
        var result = await oauthServerService.ApproveAuthorizeAsync(command, cancellationToken);

        return VoidResponse<OAuthAuthorizeDecisionResultDto>.Ok(result);
    }
}
