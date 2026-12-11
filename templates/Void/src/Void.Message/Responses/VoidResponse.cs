namespace Void.Message.Responses;

public class VoidResponse
{
    public bool Success { get; set; } = true;

    public string? Message { get; set; }

    public string? ErrorCode { get; set; }

    public string? TraceId { get; set; }

    public IReadOnlyDictionary<string, string[]>? Errors { get; set; }

    public static VoidResponse Ok(string? message = null)
    {
        return new VoidResponse
        {
            Success = true,
            Message = message
        };
    }

    public static VoidResponse Fail(
        string message,
        string? errorCode = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        return new VoidResponse
        {
            Success = false,
            Message = message,
            ErrorCode = errorCode,
            Errors = errors
        };
    }
}

public sealed class VoidResponse<T> : VoidResponse
{
    public T? Data { get; set; }

    public static VoidResponse<T> Ok(T data, string? message = null)
    {
        return new VoidResponse<T>
        {
            Success = true,
            Data = data,
            Message = message
        };
    }

    public new static VoidResponse<T> Fail(
        string message,
        string? errorCode = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        return new VoidResponse<T>
        {
            Success = false,
            Message = message,
            ErrorCode = errorCode,
            Errors = errors
        };
    }
}