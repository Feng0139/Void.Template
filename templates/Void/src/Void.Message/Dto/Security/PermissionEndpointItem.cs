namespace Void.Message.Dto.Security;

public sealed record PermissionEndpointItem(string Endpoint, string Method, string? ServiceName = null);
