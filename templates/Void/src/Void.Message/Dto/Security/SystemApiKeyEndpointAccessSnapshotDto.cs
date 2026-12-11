namespace Void.Message.Dto.Security;

public sealed record SystemApiKeyEndpointAccessSnapshotDto(
    Guid SystemApiKeyId,
    string ServiceName,
    IReadOnlyList<EndpointAccessItem> Endpoints);
