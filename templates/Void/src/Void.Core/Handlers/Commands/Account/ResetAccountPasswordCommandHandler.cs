using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class ResetAccountPasswordCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<ResetAccountPasswordCommand, VoidResponse<ResetAccountPasswordResultDto>>
{
    public async ValueTask<VoidResponse<ResetAccountPasswordResultDto>> Handle(
        ResetAccountPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.ResetPasswordAsync(command, cancellationToken);

        return VoidResponse<ResetAccountPasswordResultDto>.Ok(result);
    }
}
