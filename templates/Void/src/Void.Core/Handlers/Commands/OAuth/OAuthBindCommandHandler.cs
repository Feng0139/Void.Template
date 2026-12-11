using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuth;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuth;

public sealed class OAuthBindCommandHandler(IOAuthClientService oauthService)
    : ICommandHandler<OAuthBindCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        OAuthBindCommand command, CancellationToken cancellationToken)
    {
        await oauthService.BindAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
