using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.TwoFactor;

public sealed class SetupTwoFactorCommandHandler(ITwoFactorService twoFactorService)
    : ICommandHandler<SetupTwoFactorCommand, VoidResponse<TwoFactorSetupDto>>
{
    public async ValueTask<VoidResponse<TwoFactorSetupDto>> Handle(
        SetupTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var setup = await twoFactorService.SetupAsync(command, cancellationToken);

        return VoidResponse<TwoFactorSetupDto>.Ok(setup);
    }
}
