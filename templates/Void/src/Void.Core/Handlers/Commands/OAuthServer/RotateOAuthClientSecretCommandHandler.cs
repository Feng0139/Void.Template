using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class RotateOAuthClientSecretCommandHandler(IOAuthAppService clientService)
    : ICommandHandler<RotateOAuthClientSecretCommand, VoidResponse<OAuthClientSecretDto>>
{
    public async ValueTask<VoidResponse<OAuthClientSecretDto>> Handle(
        RotateOAuthClientSecretCommand command, CancellationToken cancellationToken)
    {
        var result = await clientService.RotateMySecretAsync(command, cancellationToken);

        return VoidResponse<OAuthClientSecretDto>.Ok(result);
    }
}
