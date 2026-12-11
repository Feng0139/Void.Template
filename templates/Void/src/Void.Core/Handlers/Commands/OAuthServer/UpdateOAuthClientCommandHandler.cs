using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class UpdateOAuthClientCommandHandler(IOAuthAppService clientService)
    : ICommandHandler<UpdateOAuthClientCommand, VoidResponse<OAuthClientDto>>
{
    public async ValueTask<VoidResponse<OAuthClientDto>> Handle(
        UpdateOAuthClientCommand command, CancellationToken cancellationToken)
    {
        var result = await clientService.UpdateMineAsync(command, cancellationToken);

        return VoidResponse<OAuthClientDto>.Ok(result);
    }
}
