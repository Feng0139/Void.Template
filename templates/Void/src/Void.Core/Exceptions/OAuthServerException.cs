using System.Net;

namespace Void.Core.Exceptions;

/// <summary>
/// RFC 6749 compliant OAuth 2.0 protocol error. Protocol endpoints serialize this as
/// <c>{ "error": "...", "error_description": "..." }</c> rather than <c>VoidResponse</c>.
/// </summary>
public sealed class OAuthServerException(
    string error,
    string description,
    HttpStatusCode statusCode = HttpStatusCode.BadRequest) : Exception(description)
{
    public string Error { get; } = error;

    public HttpStatusCode StatusCode { get; } = statusCode;
}
