namespace Void.Core.Options;

public sealed class HttpClientOptions
{
    /// <summary>Default total request timeout in seconds.</summary>
    public int TimeoutSeconds { get; set; } = 60;

    public HttpResilienceOptions Resilience { get; set; } = new();

    public HttpLoggingOptions Logging { get; set; } = new();

    /// <summary>Per-client overrides keyed by named or typed HttpClient name.</summary>
    public Dictionary<string, NamedHttpClientOptions> Clients { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class HttpResilienceOptions
{
    public bool Enable { get; set; } = true;

    /// <summary>
    /// When false (default), automatic retries are disabled for non-idempotent methods (POST / PATCH).
    /// </summary>
    public bool RetryNonIdempotent { get; set; } = false;

    public int MaxRetryAttempts { get; set; } = 3;

    public int AttemptTimeoutSeconds { get; set; } = 10;

    public int CircuitBreakerSamplingSeconds { get; set; } = 30;
}

public sealed class HttpLoggingOptions
{
    public bool Enable { get; set; } = true;

    public bool LogBody { get; set; } = false;

    public int MaxBodyLength { get; set; } = 4096;
}

public sealed class NamedHttpClientOptions
{
    public string? BaseAddress { get; set; }

    public int? TimeoutSeconds { get; set; }

    public Dictionary<string, string> Headers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}