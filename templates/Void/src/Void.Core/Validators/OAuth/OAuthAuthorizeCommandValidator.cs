using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class OAuthAuthorizeCommandValidator : AbstractValidator<OAuthAuthorizeCommand>
{
    public OAuthAuthorizeCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Provider)
            .NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");

        RuleFor(command => command.Flow)
            .IsInEnum().WithLocalizedMessage(localizer, "OAuthFlow.Invalid");
    }
}
