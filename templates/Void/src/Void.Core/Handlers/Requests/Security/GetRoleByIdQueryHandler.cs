using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRoleByIdQueryHandler(IRoleService roleService)
    : IQueryHandler<GetRoleByIdQuery, VoidResponse<RoleDto>>
{
    public async ValueTask<VoidResponse<RoleDto>> Handle(
        GetRoleByIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<RoleDto>.Ok(await roleService.GetByIdAsync(query.Id, cancellationToken));
    }
}
