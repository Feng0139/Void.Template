using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Requests.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.ApiKey;

public sealed class GetSystemApiKeysQueryHandler(IApiKeyManagementService apiKeyService)
    : IQueryHandler<GetSystemApiKeysQuery, VoidResponse<IReadOnlyList<SystemApiKeyDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<SystemApiKeyDto>>> Handle(
        GetSystemApiKeysQuery query, CancellationToken cancellationToken)
    {
        var keys = await apiKeyService.GetSystemKeysAsync(query, cancellationToken);

        return VoidResponse<IReadOnlyList<SystemApiKeyDto>>.Ok(keys);
    }
}
