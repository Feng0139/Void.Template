using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetSystemApiKeyEndpointSnapshotQueryHandler(ISecurityService securityService)
    : IQueryHandler<GetSystemApiKeyEndpointSnapshotQuery, VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>>
{
    public async ValueTask<VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>> Handle(
        GetSystemApiKeyEndpointSnapshotQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<SystemApiKeyEndpointAccessSnapshotDto>.Ok(
            await securityService.GetSystemApiKeyEndpointSnapshotAsync(
                query.SystemApiKeyId, query.ServiceName, cancellationToken));
    }
}
