using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UpdateRoleCommandHandler(IRoleService roleService)
    : ICommandHandler<UpdateRoleCommand, VoidResponse<RoleDto>>
{
    public async ValueTask<VoidResponse<RoleDto>> Handle(
        UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<RoleDto>.Ok(await roleService.UpdateAsync(command, cancellationToken));
    }
}
