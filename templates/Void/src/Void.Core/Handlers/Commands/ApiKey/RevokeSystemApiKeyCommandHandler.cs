using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Commands.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.ApiKey;

public sealed class RevokeSystemApiKeyCommandHandler(IApiKeyManagementService apiKeyService)
    : ICommandHandler<RevokeSystemApiKeyCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        RevokeSystemApiKeyCommand command, CancellationToken cancellationToken)
    {
        await apiKeyService.RevokeSystemKeyAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
