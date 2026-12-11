using System.Net;

namespace Void.Core.Exceptions;

public sealed class AuthenticationException(
    string message,
    string? errorCode = null)
    : BusinessException(HttpStatusCode.Unauthorized, message, errorCode);
