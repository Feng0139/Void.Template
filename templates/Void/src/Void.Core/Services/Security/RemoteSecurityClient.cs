using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Void.Core.Options;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Services.Security;

public interface IRemoteSecurityClient
{
    Task RegisterEndpointsAsync(
        string serviceName,
        IReadOnlyList<ServiceEndpointItem> endpoints,
        CancellationToken cancellationToken = default);

    Task<UserEndpointAccessSnapshotDto?> GetUserEndpointSnapshotAsync(
        Guid accountId,
        string serviceName,
        CancellationToken cancellationToken = default);

    Task<SystemApiKeyEndpointAccessSnapshotDto?> GetSystemApiKeyEndpointSnapshotAsync(
        Guid systemApiKeyId,
        string serviceName,
        CancellationToken cancellationToken = default);
}

public sealed class RemoteSecurityClient(
    HttpClient httpClient,
    IOptions<SecurityOptions> securityOptions)
    : IRemoteSecurityClient
{
    private const string ApiKeyHeaderName = "X-Api-Key";

    public async Task RegisterEndpointsAsync(
        string serviceName,
        IReadOnlyList<ServiceEndpointItem> endpoints,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Put, "/api/security/internal/endpoints");
        request.Content = JsonContent.Create(new { serviceName, endpoints });

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<UserEndpointAccessSnapshotDto?> GetUserEndpointSnapshotAsync(
        Guid accountId,
        string serviceName,
        CancellationToken cancellationToken = default)
    {
        var path = $"/api/security/internal/users/{accountId:D}/endpoints?serviceName={Uri.EscapeDataString(serviceName)}";
        using var request = CreateRequest(HttpMethod.Get, path);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<VoidResponse<UserEndpointAccessSnapshotDto>>(
            cancellationToken: cancellationToken);

        return payload is { Success: true } ? payload.Data : null;
    }

    public async Task<SystemApiKeyEndpointAccessSnapshotDto?> GetSystemApiKeyEndpointSnapshotAsync(
        Guid systemApiKeyId,
        string serviceName,
        CancellationToken cancellationToken = default)
    {
        var path = $"/api/security/internal/system-api-keys/{systemApiKeyId:D}/endpoints?serviceName={Uri.EscapeDataString(serviceName)}";
        using var request = CreateRequest(HttpMethod.Get, path);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>>(
            cancellationToken: cancellationToken);

        return payload is { Success: true } ? payload.Data : null;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath)
    {
        var options = securityOptions.Value;
        var baseUrl = options.CenterBaseUrl.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Security:CenterBaseUrl must be configured for remote RBAC.");

        if (string.IsNullOrWhiteSpace(options.CenterApiKey))
            throw new InvalidOperationException("Security:CenterApiKey must be configured for remote RBAC.");

        var request = new HttpRequestMessage(method, new Uri($"{baseUrl}{relativePath}"));
        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, options.CenterApiKey);
        return request;
    }
}
