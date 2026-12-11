namespace Void.Core.Services.Security;

public static class SecurityEndpointNormalizer
{
    public static string NormalizeServiceName(string? serviceName, string fallback = "default")
    {
        var candidate = string.IsNullOrWhiteSpace(serviceName) ? fallback : serviceName;
        var trimmed = candidate.Trim().ToLowerInvariant();
        return string.IsNullOrEmpty(trimmed) ? "default" : trimmed;
    }

    public static string NormalizeEndpoint(string endpoint)
    {
        var trimmed = endpoint.Trim().ToLowerInvariant();
        if (!trimmed.StartsWith('/'))
            trimmed = "/" + trimmed;

        return trimmed.Length > 1 ? trimmed.TrimEnd('/') : trimmed;
    }

    public static string NormalizeMethod(string method)
    {
        return method.Trim().ToUpperInvariant();
    }
}
