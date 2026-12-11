using Mediator;
using Void.Core.Services.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Requests.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.ApiKey;

public sealed class VerifyApiKeyQueryHandler(IApiKeyManagementService apiKeyManagementService)
    : IQueryHandler<VerifyApiKeyQuery, VoidResponse<ApiKeyVerificationResultDto>>
{
    public async ValueTask<VoidResponse<ApiKeyVerificationResultDto>> Handle(
        VerifyApiKeyQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<ApiKeyVerificationResultDto>.Ok(
            await apiKeyManagementService.VerifyApiKeyAsync(query, cancellationToken));
    }
}
