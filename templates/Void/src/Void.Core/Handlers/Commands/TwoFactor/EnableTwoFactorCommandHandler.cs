using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.TwoFactor;

public sealed class EnableTwoFactorCommandHandler(ITwoFactorService twoFactorService)
    : ICommandHandler<EnableTwoFactorCommand, VoidResponse<TwoFactorRecoveryCodesDto>>
{
    public async ValueTask<VoidResponse<TwoFactorRecoveryCodesDto>> Handle(
        EnableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var codes = await twoFactorService.EnableAsync(command, cancellationToken);

        return VoidResponse<TwoFactorRecoveryCodesDto>.Ok(codes);
    }
}
