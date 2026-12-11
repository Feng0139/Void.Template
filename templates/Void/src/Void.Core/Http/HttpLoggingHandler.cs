using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Void.Core.Middlewares.Logging;
using Void.Core.Options;

namespace Void.Core.Http;

/// <summary>
/// Logs outbound HTTP requests with elapsed time and redacted query parameters.
/// Registered as Transient via <c>AddHttpMessageHandler</c>; must not implement <c>IDependency</c>.
/// </summary>
public sealed class HttpLoggingHandler(
    ILogger<HttpLoggingHandler> logger,
    IOptionsMonitor<HttpClientOptions> optionsMonitor) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var loggingOptions = optionsMonitor.CurrentValue.Logging;
        if (!loggingOptions.Enable)
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        var method = request.Method.Method;
        var sanitizedUri = SanitizeUri(request.RequestUri);
        var requestBody = loggingOptions.LogBody
            ? await ReadBodySafelyAsync(request.Content, loggingOptions.MaxBodyLength, cancellationToken).ConfigureAwait(false)
            : null;

        var startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            var statusCode = (int)response.StatusCode;

            var responseBody = loggingOptions.LogBody
                ? await ReadBodySafelyAsync(response.Content, loggingOptions.MaxBodyLength, cancellationToken).ConfigureAwait(false)
                : null;

            if (response.IsSuccessStatusCode)
            {
                if (loggingOptions.LogBody)
                {
                    logger.LogInformation(
                        "HTTP {Method} {Uri} responded {StatusCode} in {ElapsedMs:F1}ms | RequestBody: {RequestBody} | ResponseBody: {ResponseBody}",
                        method, sanitizedUri, statusCode, elapsedMs, requestBody, responseBody);
                }
                else
                {
                    logger.LogInformation(
                        "HTTP {Method} {Uri} responded {StatusCode} in {ElapsedMs:F1}ms",
                        method, sanitizedUri, statusCode, elapsedMs);
                }
            }
            else
            {
                if (loggingOptions.LogBody)
                {
                    logger.LogWarning(
                        "HTTP {Method} {Uri} responded {StatusCode} in {ElapsedMs:F1}ms | RequestBody: {RequestBody} | ResponseBody: {ResponseBody}",
                        method, sanitizedUri, statusCode, elapsedMs, requestBody, responseBody);
                }
                else
                {
                    logger.LogWarning(
                        "HTTP {Method} {Uri} responded {StatusCode} in {ElapsedMs:F1}ms",
                        method, sanitizedUri, statusCode, elapsedMs);
                }
            }

            return response;
        }
        catch (Exception ex)
        {
            var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            logger.LogError(ex, "HTTP {Method} {Uri} failed after {ElapsedMs:F1}ms", method, sanitizedUri, elapsedMs);
            throw;
        }
    }

    private static string SanitizeUri(Uri? uri)
    {
        if (uri is null)
            return string.Empty;

        if (string.IsNullOrEmpty(uri.Query))
            return uri.ToString();

        var basePart = uri.IsAbsoluteUri
            ? uri.GetLeftPart(UriPartial.Path)
            : uri.OriginalString.Split('?', 2)[0];

        var query = uri.Query.TrimStart('?');
        var sanitizedPairs = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair =>
            {
                var separatorIndex = pair.IndexOf('=');
                if (separatorIndex < 0)
                    return pair;

                var key = pair[..separatorIndex];
                return IsSensitiveQueryKey(key) ? $"{key}={LogSanitizer.Redacted}" : pair;
            });

        return $"{basePart}?{string.Join('&', sanitizedPairs)}";
    }

    private static bool IsSensitiveQueryKey(string key)
    {
        var unescaped = Uri.UnescapeDataString(key);
        if (LogSanitizer.IsSensitiveName(unescaped))
            return true;

        var normalized = string.Concat(unescaped.Where(char.IsLetterOrDigit)).ToLowerInvariant();
        return normalized.Contains("signature", StringComparison.Ordinal)
               || normalized is "key" or "sig" or "auth";
    }

    private static async Task<string?> ReadBodySafelyAsync(
        HttpContent? content,
        int maxLength,
        CancellationToken cancellationToken)
    {
        if (content is null || !IsTextMediaType(content.Headers.ContentType?.MediaType))
            return null;

        await content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
        var body = await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (maxLength > 0 && body.Length > maxLength)
            return $"{body[..maxLength]}... (truncated)";

        return body;
    }

    private static bool IsTextMediaType(string? mediaType)
    {
        if (string.IsNullOrWhiteSpace(mediaType))
            return false;

        return mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
               || mediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase)
               || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
               || mediaType.Equals("application/xml", StringComparison.OrdinalIgnoreCase)
               || mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
               || mediaType.Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
    }
}
