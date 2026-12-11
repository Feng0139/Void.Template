using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuthServer;

namespace Void.Core.Validators.OAuthServer;

public sealed class RevokeOAuthConsentCommandValidator : AbstractValidator<RevokeOAuthConsentCommand>
{
    public RevokeOAuthConsentCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.ClientId)
            .NotEmpty().WithLocalizedMessage(localizer, "OAuthClientId.Required");
    }
}
