using Mediator;
using Microsoft.Extensions.Localization;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Attributes;

namespace Void.Core.Middlewares.TwoFactor;

public sealed class TwoFactorBehavior<TMessage, TResponse>(
    ICurrentUser currentUser,
    IStringLocalizer<ErrorMessages> localizer
//#if (EnableTwoFactorCenter)
    , ITwoFactorService twoFactorService
//#endif
    )
    : IPipelineBehavior<TMessage, TResponse> where TMessage : IMessage
{
    private static readonly bool RequiresTwoFactor =
        typeof(TMessage).IsDefined(typeof(RequireTwoFactorAttribute), inherit: false);

    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (!RequiresTwoFactor)
            return await next(message, cancellationToken);

        if (!currentUser.IsAuthenticated || currentUser.Id is not { } accountId)
            throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        if (currentUser.IsTwoFactorAuthenticated)
            return await next(message, cancellationToken);

//#if (EnableTwoFactorCenter)
        var isEnabled = await twoFactorService.IsEnabledAsync(accountId, cancellationToken);
//#endif
/*#if (EnableTwoFactorClient)
        var isEnabled = currentUser.IsTwoFactorEnabled;
#endif*/

        if (isEnabled)
            throw new ForbiddenException(
                localizer.GetError("TWO_FACTOR_AUTHENTICATION_REQUIRED"),
                "TWO_FACTOR_AUTHENTICATION_REQUIRED");

        return await next(message, cancellationToken);
    }
}
