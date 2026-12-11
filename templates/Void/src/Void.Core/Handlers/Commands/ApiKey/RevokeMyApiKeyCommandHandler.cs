using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Commands.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.ApiKey;

public sealed class RevokeMyApiKeyCommandHandler(IApiKeyManagementService apiKeyService)
    : ICommandHandler<RevokeMyApiKeyCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        RevokeMyApiKeyCommand command, CancellationToken cancellationToken)
    {
        await apiKeyService.RevokeMyKeyAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
