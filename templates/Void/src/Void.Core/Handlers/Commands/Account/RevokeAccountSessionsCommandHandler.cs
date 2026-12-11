using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class RevokeAccountSessionsCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<RevokeAccountSessionsCommand, VoidResponse<RevokeAccountSessionsResultDto>>
{
    public async ValueTask<VoidResponse<RevokeAccountSessionsResultDto>> Handle(
        RevokeAccountSessionsCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.RevokeSessionsAsync(command, cancellationToken);

        return VoidResponse<RevokeAccountSessionsResultDto>.Ok(result);
    }
}
