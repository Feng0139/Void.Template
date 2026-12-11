using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRoleTreeQueryHandler(IRoleService roleService)
    : IQueryHandler<GetRoleTreeQuery, VoidResponse<IReadOnlyList<RoleTreeNodeDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<RoleTreeNodeDto>>> Handle(
        GetRoleTreeQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<RoleTreeNodeDto>>.Ok(await roleService.GetTreeAsync(query, cancellationToken));
    }
}
