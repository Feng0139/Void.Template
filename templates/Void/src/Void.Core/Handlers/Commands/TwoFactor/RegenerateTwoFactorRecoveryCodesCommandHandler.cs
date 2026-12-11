using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.TwoFactor;

public sealed class RegenerateTwoFactorRecoveryCodesCommandHandler(ITwoFactorService twoFactorService)
    : ICommandHandler<RegenerateTwoFactorRecoveryCodesCommand, VoidResponse<TwoFactorRecoveryCodesDto>>
{
    public async ValueTask<VoidResponse<TwoFactorRecoveryCodesDto>> Handle(
        RegenerateTwoFactorRecoveryCodesCommand command, CancellationToken cancellationToken)
    {
        var codes = await twoFactorService.RegenerateRecoveryCodesAsync(command, cancellationToken);

        return VoidResponse<TwoFactorRecoveryCodesDto>.Ok(codes);
    }
}
