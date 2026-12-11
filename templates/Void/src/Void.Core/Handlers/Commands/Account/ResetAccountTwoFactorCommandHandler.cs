using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class ResetAccountTwoFactorCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<ResetAccountTwoFactorCommand, VoidResponse<RevokeAccountSessionsResultDto>>
{
    public async ValueTask<VoidResponse<RevokeAccountSessionsResultDto>> Handle(
        ResetAccountTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.ResetTwoFactorAsync(command, cancellationToken);

        return VoidResponse<RevokeAccountSessionsResultDto>.Ok(result);
    }
}
