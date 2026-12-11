using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetRolesBySystemApiKeyIdQueryHandler(ISystemApiKeyRoleService systemApiKeyRoleService)
    : IQueryHandler<GetRolesBySystemApiKeyIdQuery, VoidResponse<SystemApiKeyRolesResultDto>>
{
    public async ValueTask<VoidResponse<SystemApiKeyRolesResultDto>> Handle(
        GetRolesBySystemApiKeyIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<SystemApiKeyRolesResultDto>.Ok(
            await systemApiKeyRoleService.GetRolesBySystemApiKeyIdAsync(query.SystemApiKeyId, cancellationToken));
    }
}
