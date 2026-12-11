using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Commands.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.ApiKey;

public sealed class CreateMyApiKeyCommandHandler(IApiKeyManagementService apiKeyService)
    : ICommandHandler<CreateMyApiKeyCommand, VoidResponse<UserApiKeyCreatedDto>>
{
    public async ValueTask<VoidResponse<UserApiKeyCreatedDto>> Handle(
        CreateMyApiKeyCommand command, CancellationToken cancellationToken)
    {
        var created = await apiKeyService.CreateMyKeyAsync(command, cancellationToken);

        return VoidResponse<UserApiKeyCreatedDto>.Ok(created);
    }
}
