using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Commands.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.ApiKey;

public sealed class CreateSystemApiKeyCommandHandler(IApiKeyManagementService apiKeyService)
    : ICommandHandler<CreateSystemApiKeyCommand, VoidResponse<SystemApiKeyCreatedDto>>
{
    public async ValueTask<VoidResponse<SystemApiKeyCreatedDto>> Handle(
        CreateSystemApiKeyCommand command, CancellationToken cancellationToken)
    {
        var created = await apiKeyService.CreateSystemKeyAsync(command, cancellationToken);

        return VoidResponse<SystemApiKeyCreatedDto>.Ok(created);
    }
}
