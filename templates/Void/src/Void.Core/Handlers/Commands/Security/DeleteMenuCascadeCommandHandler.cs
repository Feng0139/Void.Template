using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class DeleteMenuCascadeCommandHandler(IMenuService menuService)
    : ICommandHandler<DeleteMenuCascadeCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DeleteMenuCascadeCommand command, CancellationToken cancellationToken)
    {
        await menuService.DeleteCascadeAsync(command, cancellationToken);
        return VoidResponse.Ok();
    }
}
