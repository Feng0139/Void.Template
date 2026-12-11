using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRoleListQueryHandler(IRoleService roleService)
    : IQueryHandler<GetRoleListQuery, VoidResponse<IReadOnlyList<RoleDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<RoleDto>>> Handle(
        GetRoleListQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<RoleDto>>.Ok(await roleService.GetListAsync(query, cancellationToken));
    }
}
