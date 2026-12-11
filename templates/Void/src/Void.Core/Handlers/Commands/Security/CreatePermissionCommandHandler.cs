using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class CreatePermissionCommandHandler(IPermissionService permissionService)
    : ICommandHandler<CreatePermissionCommand, VoidResponse<PermissionDto>>
{
    public async ValueTask<VoidResponse<PermissionDto>> Handle(
        CreatePermissionCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<PermissionDto>.Ok(await permissionService.CreateAsync(command, cancellationToken));
    }
}
