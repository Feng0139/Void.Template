using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRoleConflictMatrixListQueryHandler(IRoleService roleService)
    : IQueryHandler<GetRoleConflictMatrixListQuery, VoidResponse<IReadOnlyList<RoleConflictMatrixDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<RoleConflictMatrixDto>>> Handle(
        GetRoleConflictMatrixListQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<RoleConflictMatrixDto>>.Ok(await roleService.GetConflictMatrixListAsync(query, cancellationToken));
    }
}
