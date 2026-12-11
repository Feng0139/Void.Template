namespace Void.Message.Dto.Security;

public sealed record UserEndpointAccessSnapshotDto(
    Guid AccountId,
    string ServiceName,
    bool IsSuperAdmin,
    IReadOnlyList<EndpointAccessItem> Endpoints);
