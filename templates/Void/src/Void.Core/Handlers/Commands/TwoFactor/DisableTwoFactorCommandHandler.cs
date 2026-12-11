using Mediator;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.TwoFactor;

public sealed class DisableTwoFactorCommandHandler(ITwoFactorService twoFactorService)
    : ICommandHandler<DisableTwoFactorCommand, VoidResponse>
{
    public async ValueTask<VoidResponse> Handle(
        DisableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        await twoFactorService.DisableAsync(command, cancellationToken);

        return VoidResponse.Ok();
    }
}
