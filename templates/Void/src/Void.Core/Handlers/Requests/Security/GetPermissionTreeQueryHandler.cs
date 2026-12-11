using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetPermissionTreeQueryHandler(IPermissionService permissionService)
    : IQueryHandler<GetPermissionTreeQuery, VoidResponse<IReadOnlyList<PermissionTreeNodeDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<PermissionTreeNodeDto>>> Handle(
        GetPermissionTreeQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<PermissionTreeNodeDto>>.Ok(await permissionService.GetTreeAsync(query, cancellationToken));
    }
}
