using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetEndpointsByPermissionIdQueryHandler(IPermissionService permissionService)
    : IQueryHandler<GetEndpointsByPermissionIdQuery, VoidResponse<IReadOnlyList<PermissionEndpointDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<PermissionEndpointDto>>> Handle(
        GetEndpointsByPermissionIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<PermissionEndpointDto>>.Ok(await permissionService.GetEndpointsByPermissionIdAsync(query.PermissionId, cancellationToken));
    }
}
