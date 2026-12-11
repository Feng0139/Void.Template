using Void.Core.Services.ApiKey;
using Void.Message.Requests.ApiKey;

namespace Void.Api.Authentication.ApiKey;

public sealed class ApiKeyService(IApiKeyManagementService apiKeyManagementService)
    : IApiKeyService
{
    public async Task<ApiKeyIdentity?> ResolveAsync(string apiKey, CancellationToken cancellationToken)
    {
        var result = await apiKeyManagementService.VerifyApiKeyAsync(
            new VerifyApiKeyQuery(apiKey), cancellationToken);

        if (!result.IsValid || result.Kind is null || result.KeyId is null || string.IsNullOrWhiteSpace(result.Name))
            return null;

        return new ApiKeyIdentity(result.Kind.Value, result.KeyId.Value, result.AccountId, result.Name);
    }

    public static string HashApiKey(string apiKey)
    {
        return ApiKeyManagementService.HashApiKey(apiKey);
    }
}
