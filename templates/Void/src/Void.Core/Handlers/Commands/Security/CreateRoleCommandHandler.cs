using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class CreateRoleCommandHandler(IRoleService roleService)
    : ICommandHandler<CreateRoleCommand, VoidResponse<RoleDto>>
{
    public async ValueTask<VoidResponse<RoleDto>> Handle(
        CreateRoleCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<RoleDto>.Ok(await roleService.CreateAsync(command, cancellationToken));
    }
}
