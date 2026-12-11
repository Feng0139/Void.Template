using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthCallbackCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthCallbackCommand, VoidResponse<OAuthCallbackResult>>
{
    public async ValueTask<VoidResponse<OAuthCallbackResult>> Handle(
        OAuthCallbackCommand command, CancellationToken cancellationToken)
    {
        var result = await oauthService.CallbackAsync(
            command.Provider,
            new OAuthCallbackContext(command.Code, command.State, string.Empty, string.Empty),
            cancellationToken);

        return VoidResponse<OAuthCallbackResult>.Ok(result);
    }
}
