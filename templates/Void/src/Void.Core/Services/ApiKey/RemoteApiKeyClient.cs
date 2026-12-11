using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Void.Core.Options;
using Void.Message.Dto.ApiKey;
using Void.Message.Responses;

namespace Void.Core.Services.ApiKey;

public interface IRemoteApiKeyClient
{
    Task<ApiKeyVerificationResultDto?> VerifyApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default);
}

public sealed class RemoteApiKeyClient(
    HttpClient httpClient,
    IOptions<ApiKeyOptions> apiKeyOptions
//#if (IncludeRBAC)
    , IOptions<SecurityOptions>? securityOptions = null
//#endif
    )
    : IRemoteApiKeyClient
{
    private const string ApiKeyHeaderName = "X-Api-Key";

    public async Task<ApiKeyVerificationResultDto?> VerifyApiKeyAsync(
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, "/api/api-keys/internal/verify");
        request.Content = JsonContent.Create(new { apiKey });

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<VoidResponse<ApiKeyVerificationResultDto>>(
            cancellationToken: cancellationToken);

        return payload is { Success: true } ? payload.Data : null;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
    {
        var baseUrl = ResolveCenterBaseUrl();
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("ApiKey:CenterBaseUrl must be configured for remote API key verification.");

        var centerApiKey = ResolveCenterApiKey();
        if (string.IsNullOrWhiteSpace(centerApiKey))
            throw new InvalidOperationException("ApiKey:CenterApiKey must be configured for remote API key verification.");

        var request = new HttpRequestMessage(method, new Uri($"{baseUrl}{relativePath}"));
        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, centerApiKey);
        return request;
    }

    private string ResolveCenterBaseUrl()
    {
        var configured = apiKeyOptions.Value.CenterBaseUrl.Trim().TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

//#if (IncludeRBAC)
        return securityOptions?.Value.CenterBaseUrl.Trim().TrimEnd('/') ?? string.Empty;
//#endif
/*#if (!IncludeRBAC)
        return string.Empty;
#endif*/
    }

    private string ResolveCenterApiKey()
    {
        var configured = apiKeyOptions.Value.CenterApiKey.Trim();
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

//#if (IncludeRBAC)
        return securityOptions?.Value.CenterApiKey.Trim() ?? string.Empty;
//#endif
/*#if (!IncludeRBAC)
        return string.Empty;
#endif*/
    }
}
