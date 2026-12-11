using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetUserEndpointSnapshotQueryHandler(ISecurityService securityService)
    : IQueryHandler<GetUserEndpointSnapshotQuery, VoidResponse<UserEndpointAccessSnapshotDto>>
{
    public async ValueTask<VoidResponse<UserEndpointAccessSnapshotDto>> Handle(
        GetUserEndpointSnapshotQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<UserEndpointAccessSnapshotDto>.Ok(
            await securityService.GetUserEndpointSnapshotAsync(
                query.AccountId, query.ServiceName, cancellationToken));
    }
}
