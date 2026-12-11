namespace Void.Message.Dto.Security;

public sealed record ServiceEndpointItem(
    string Controller,
    string Endpoint,
    string Method,
    string? Description);
