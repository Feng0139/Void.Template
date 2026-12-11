using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class DeleteOAuthClientCommandHandler(IOAuthAppService clientService)
    : ICommandHandler<DeleteOAuthClientCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DeleteOAuthClientCommand command, CancellationToken cancellationToken)
    {
        await clientService.DeleteMineAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
