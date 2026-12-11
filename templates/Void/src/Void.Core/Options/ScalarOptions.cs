namespace Void.Core.Options;

/// <summary>Scalar / OpenAPI documentation configuration. Bound from the "Scalar" section.</summary>
public sealed class ScalarOptions
{
    /// <summary>Enables the OpenAPI document and Scalar UI.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>Forces the server URL in the Scalar UI to HTTPS (use behind a TLS-terminating proxy).</summary>
    public bool ForceHttps { get; init; }
}
