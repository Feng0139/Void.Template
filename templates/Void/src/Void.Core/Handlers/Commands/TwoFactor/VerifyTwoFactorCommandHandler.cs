using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.TwoFactor;

public sealed class VerifyTwoFactorCommandHandler(ITwoFactorService twoFactorService)
    : ICommandHandler<VerifyTwoFactorCommand, VoidResponse<AuthTokenDto>>
{
    public async ValueTask<VoidResponse<AuthTokenDto>> Handle(
        VerifyTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var tokens = await twoFactorService.VerifyStepUpAsync(command, cancellationToken);

        return VoidResponse<AuthTokenDto>.Ok(tokens);
    }
}
