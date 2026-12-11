using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Requests.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.ApiKey;

public sealed class GetMyApiKeysQueryHandler(IApiKeyManagementService apiKeyService)
    : IQueryHandler<GetMyApiKeysQuery, VoidResponse<IReadOnlyList<UserApiKeyDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<UserApiKeyDto>>> Handle(
        GetMyApiKeysQuery query, CancellationToken cancellationToken)
    {
        var keys = await apiKeyService.GetMyKeysAsync(query, cancellationToken);

        return VoidResponse<IReadOnlyList<UserApiKeyDto>>.Ok(keys);
    }
}
