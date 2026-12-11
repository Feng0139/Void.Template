using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRolesByUserIdQueryHandler(IUserRoleService userRoleService)
    : IQueryHandler<GetRolesByUserIdQuery, VoidResponse<UserRolesResultDto>>
{
    public async ValueTask<VoidResponse<UserRolesResultDto>> Handle(
        GetRolesByUserIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<UserRolesResultDto>.Ok(await userRoleService.GetRolesByUserIdAsync(query.AccountId, cancellationToken));
    }
}
