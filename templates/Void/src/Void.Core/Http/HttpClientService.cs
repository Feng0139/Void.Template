using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Void.Core.DependencyInjection;

namespace Void.Core.Http;

public interface IHttpClientService
{
    Task<TResponse?> GetAsync<TResponse>(
        string requestUri,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default);

    Task<TResponse?> PostAsync<TRequest, TResponse>(
        string requestUri,
        TRequest body,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default);

    Task<TResponse?> PutAsync<TRequest, TResponse>(
        string requestUri,
        TRequest body,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string requestUri,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default);

    Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string? clientName = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// General-purpose HTTP client service backed by <see cref="IHttpClientFactory"/> and <see cref="System.Text.Json"/>.
/// </summary>
public sealed class HttpClientService(IHttpClientFactory httpClientFactory) : IHttpClientService, ISingletonDependency
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<TResponse?> GetAsync<TResponse>(
        string requestUri,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, requestUri, headers);
        using var response = await SendAsync(request, clientName, cancellationToken).ConfigureAwait(false);

        return await ReadResponseAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TResponse?> PostAsync<TRequest, TResponse>(
        string requestUri,
        TRequest body,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, requestUri, headers);
        request.Content = JsonContent.Create(body, options: JsonOptions);

        using var response = await SendAsync(request, clientName, cancellationToken).ConfigureAwait(false);

        return await ReadResponseAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TResponse?> PutAsync<TRequest, TResponse>(
        string requestUri,
        TRequest body,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Put, requestUri, headers);
        request.Content = JsonContent.Create(body, options: JsonOptions);

        using var response = await SendAsync(request, clientName, cancellationToken).ConfigureAwait(false);

        return await ReadResponseAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(
        string requestUri,
        string? clientName = null,
        IDictionary<string, string>? headers = null,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, requestUri, headers);
        using var response = await SendAsync(request, clientName, cancellationToken).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();
    }

    public Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string? clientName = null,
        CancellationToken cancellationToken = default)
    {
        var client = string.IsNullOrWhiteSpace(clientName)
            ? httpClientFactory.CreateClient()
            : httpClientFactory.CreateClient(clientName);

        return client.SendAsync(request, cancellationToken);
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string requestUri,
        IDictionary<string, string>? headers)
    {
        var request = new HttpRequestMessage(method, requestUri);

        if (headers is not null)
        {
            foreach (var (key, value) in headers)
                request.Headers.TryAddWithoutValidation(key, value);
        }

        return request;
    }

    private static async Task<TResponse?> ReadResponseAsync<TResponse>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        response.EnsureSuccessStatusCode();

        if (response.StatusCode == HttpStatusCode.NoContent || response.Content.Headers.ContentLength == 0)
            return default;

        return await response.Content.ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken).ConfigureAwait(false);
    }
}
