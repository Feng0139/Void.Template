using System.Net;

namespace Void.Core.Exceptions;

public sealed class ForbiddenException(string message, string? errorCode = "FORBIDDEN")
    : BusinessException(HttpStatusCode.Forbidden, message, errorCode);
