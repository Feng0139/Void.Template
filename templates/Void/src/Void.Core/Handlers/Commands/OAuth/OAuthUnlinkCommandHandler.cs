using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthUnlinkCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthUnlinkCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        OAuthUnlinkCommand command, CancellationToken cancellationToken)
    {
        await oauthService.UnlinkAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
