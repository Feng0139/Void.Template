using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetPermissionListQueryHandler(IPermissionService permissionService)
    : IQueryHandler<GetPermissionListQuery, VoidResponse<IReadOnlyList<PermissionDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<PermissionDto>>> Handle(
        GetPermissionListQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<PermissionDto>>.Ok(await permissionService.GetListAsync(query, cancellationToken));
    }
}
