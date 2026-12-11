namespace Void.Message.Dto.Security;

public sealed record PermissionEndpointDto(
    Guid Id,
    Guid PermissionId,
    string ServiceName,
    string Endpoint,
    string Method);
