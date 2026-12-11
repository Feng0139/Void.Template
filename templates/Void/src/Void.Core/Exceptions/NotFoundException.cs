using System.Net;

namespace Void.Core.Exceptions;

public sealed class NotFoundException(string message, string? errorCode = "NOT_FOUND")
    : BusinessException(HttpStatusCode.NotFound, message, errorCode);
