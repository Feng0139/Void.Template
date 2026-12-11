using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetPermissionByIdQueryHandler(IPermissionService permissionService)
    : IQueryHandler<GetPermissionByIdQuery, VoidResponse<PermissionDto>>
{
    public async ValueTask<VoidResponse<PermissionDto>> Handle(
        GetPermissionByIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<PermissionDto>.Ok(await permissionService.GetByIdAsync(query.Id, cancellationToken));
    }
}
