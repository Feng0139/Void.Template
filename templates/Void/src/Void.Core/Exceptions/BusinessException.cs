using System.Net;

namespace Void.Core.Exceptions;

public abstract class BusinessException(
    HttpStatusCode code,
    string message,
    string? errorCode = null) : Exception(message)
{
    public HttpStatusCode Code { get; } = code;

    public string? ErrorCode { get; } = errorCode;
}