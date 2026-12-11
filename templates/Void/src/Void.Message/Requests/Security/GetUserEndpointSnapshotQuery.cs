using Mediator;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Message.Requests.Security;

public sealed record GetUserEndpointSnapshotQuery(Guid AccountId, string ServiceName)
    : IQuery<VoidResponse<UserEndpointAccessSnapshotDto>>;
