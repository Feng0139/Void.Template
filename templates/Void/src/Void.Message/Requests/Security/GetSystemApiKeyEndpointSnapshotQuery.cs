using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetSystemApiKeyEndpointSnapshotQuery(Guid SystemApiKeyId, string ServiceName)
    : IQuery<VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>>;
