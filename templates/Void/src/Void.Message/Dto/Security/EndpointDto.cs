namespace Void.Message.Dto.Security;

public sealed record EndpointDto(
    string ServiceName,
    string Controller,
    string Endpoint,
    string Method,
    string? Description);
