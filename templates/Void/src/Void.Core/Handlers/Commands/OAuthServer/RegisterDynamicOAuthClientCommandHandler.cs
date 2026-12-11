using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;

namespace Void.Core.Handlers.Commands.OAuthServer;

public sealed class RegisterDynamicOAuthClientCommandHandler(IOAuthAppService appService)
    : ICommandHandler<RegisterDynamicOAuthClientCommand, OAuthClientRegistrationResponse>
{
    public async ValueTask<OAuthClientRegistrationResponse> Handle(
        RegisterDynamicOAuthClientCommand command, CancellationToken cancellationToken)
    {
        return await appService.RegisterDynamicAsync(command, cancellationToken);
    }
}
