using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class CreateOAuthClientCommandHandler(IOAuthAppService clientService)
    : ICommandHandler<CreateOAuthClientCommand, VoidResponse<OAuthClientCreatedDto>>
{
    public async ValueTask<VoidResponse<OAuthClientCreatedDto>> Handle(
        CreateOAuthClientCommand command, CancellationToken cancellationToken)
    {
        var result = await clientService.CreateAsync(command, cancellationToken);

        return VoidResponse<OAuthClientCreatedDto>.Ok(result);
    }
}
