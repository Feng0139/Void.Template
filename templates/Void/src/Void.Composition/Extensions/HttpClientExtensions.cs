using Correlate.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Void.Core.Extensions;
using Void.Core.Http;
using Void.Core.Options;

namespace Void.Composition.Extensions;

public static class HttpClientExtensions
{
    public static IServiceCollection AddHttpClients(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var httpOptions = OptionsExtensions.BindOptions<HttpClientOptions>(configuration);
        var defaultTimeoutSeconds = Math.Max(1, httpOptions.TimeoutSeconds);

        services.AddTransient<HttpLoggingHandler>();

        services.ConfigureHttpClientDefaults(builder =>
        {
            builder.ConfigureHttpClient(client =>
            {
                // When resilience is enabled, TotalRequestTimeout governs the overall deadline
                // so HttpClient.Timeout stays infinite to avoid conflicting timeouts.
                client.Timeout = httpOptions.Resilience.Enable
                    ? Timeout.InfiniteTimeSpan
                    : TimeSpan.FromSeconds(defaultTimeoutSeconds);
            });

            // Handler order (outer -> inner): Correlate -> StandardResilience -> HttpLogging.
            // Logging sits inside resilience so each real network attempt records its own status and latency.
            builder.CorrelateRequests();

            if (httpOptions.Resilience.Enable)
            {
                builder.AddStandardResilienceHandler(options =>
                {
                    var attemptSeconds = Math.Max(1, httpOptions.Resilience.AttemptTimeoutSeconds);
                    var totalSeconds = Math.Max(defaultTimeoutSeconds, attemptSeconds);
                    var samplingSeconds = Math.Max(httpOptions.Resilience.CircuitBreakerSamplingSeconds, attemptSeconds * 2);

                    options.Retry.MaxRetryAttempts = Math.Max(0, httpOptions.Resilience.MaxRetryAttempts);
                    if (!httpOptions.Resilience.RetryNonIdempotent)
                        options.Retry.DisableFor(HttpMethod.Post, HttpMethod.Patch);

                    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(attemptSeconds);
                    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(totalSeconds);
                    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(samplingSeconds);
                });
            }

            builder.AddHttpMessageHandler<HttpLoggingHandler>();
        });

        foreach (var (name, clientOptions) in httpOptions.Clients)
        {
            services.AddHttpClient(name, client => ApplyNamedClientOptions(client, clientOptions, httpOptions.Resilience.Enable));
            ApplyNamedResilienceTimeout(services, name, clientOptions, httpOptions.Resilience.Enable);
        }

        return services;
    }

    /// <summary>
    /// Registers a typed HTTP client bound to <c>HttpClient:Clients:&lt;clientName&gt;</c>
    /// while automatically inheriting global Correlate, resilience, and logging defaults.
    /// </summary>
    public static IHttpClientBuilder AddTypedHttpClient<TInterface, TClient>(
        this IServiceCollection services,
        IConfiguration configuration,
        string? clientName = null)
        where TInterface : class
        where TClient : class, TInterface
    {
        var name = string.IsNullOrWhiteSpace(clientName) ? typeof(TClient).Name : clientName;
        var httpOptions = OptionsExtensions.BindOptions<HttpClientOptions>(configuration);
        var hasClientOptions = httpOptions.Clients.TryGetValue(name, out var clientOptions);

        var builder = services.AddHttpClient<TInterface, TClient>(name, client =>
        {
            if (hasClientOptions && clientOptions is not null)
                ApplyNamedClientOptions(client, clientOptions, httpOptions.Resilience.Enable);
        });

        if (hasClientOptions && clientOptions is not null)
            ApplyNamedResilienceTimeout(services, name, clientOptions, httpOptions.Resilience.Enable);

        return builder;
    }

    private static void ApplyNamedClientOptions(
        HttpClient client,
        NamedHttpClientOptions clientOptions,
        bool resilienceEnabled)
    {
        if (!string.IsNullOrWhiteSpace(clientOptions.BaseAddress))
            client.BaseAddress = new Uri(clientOptions.BaseAddress);

        if (!resilienceEnabled && clientOptions.TimeoutSeconds is > 0)
            client.Timeout = TimeSpan.FromSeconds(clientOptions.TimeoutSeconds.Value);

        foreach (var (key, value) in clientOptions.Headers)
        {
            if (!client.DefaultRequestHeaders.Contains(key))
                client.DefaultRequestHeaders.TryAddWithoutValidation(key, value);
        }
    }

    private static void ApplyNamedResilienceTimeout(
        IServiceCollection services,
        string clientName,
        NamedHttpClientOptions clientOptions,
        bool resilienceEnabled)
    {
        if (!resilienceEnabled || clientOptions.TimeoutSeconds is not > 0)
            return;

        var totalTimeout = TimeSpan.FromSeconds(clientOptions.TimeoutSeconds.Value);

        services.Configure<HttpStandardResilienceOptions>($"{clientName}-standard", options =>
        {
            options.TotalRequestTimeout.Timeout = totalTimeout;
            if (options.AttemptTimeout.Timeout > totalTimeout)
                options.AttemptTimeout.Timeout = totalTimeout;
        });
    }
}
