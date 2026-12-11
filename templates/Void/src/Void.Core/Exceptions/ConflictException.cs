using System.Net;

namespace Void.Core.Exceptions;

public sealed class ConflictException(
    string message,
    string? errorCode = null)
    : BusinessException(HttpStatusCode.Conflict, message, errorCode);
