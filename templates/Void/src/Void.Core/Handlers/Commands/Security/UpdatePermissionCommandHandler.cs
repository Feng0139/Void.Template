using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UpdatePermissionCommandHandler(IPermissionService permissionService)
    : ICommandHandler<UpdatePermissionCommand, VoidResponse<PermissionDto>>
{
    public async ValueTask<VoidResponse<PermissionDto>> Handle(
        UpdatePermissionCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<PermissionDto>.Ok(await permissionService.UpdateAsync(command, cancellationToken));
    }
}
