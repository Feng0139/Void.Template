using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class GetOAuthProviderTokenCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<GetOAuthProviderTokenCommand, VoidResponse<OAuthProviderTokenDto>>
{
    public async ValueTask<VoidResponse<OAuthProviderTokenDto>> Handle(
        GetOAuthProviderTokenCommand command, CancellationToken cancellationToken)
    {
        var token = await oauthService.GetValidTokenAsync(
            command.AccountId, command.Provider, command.ForceRefresh, cancellationToken);

        return VoidResponse<OAuthProviderTokenDto>.Ok(token);
    }
}
