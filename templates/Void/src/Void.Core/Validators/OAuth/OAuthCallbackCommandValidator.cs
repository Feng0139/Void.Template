using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class OAuthCallbackCommandValidator : AbstractValidator<OAuthCallbackCommand>
{
    public OAuthCallbackCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Provider).NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");
        RuleFor(command => command.Code).NotEmpty().WithLocalizedMessage(localizer, "Code.Required");
        RuleFor(command => command.State).NotEmpty().WithLocalizedMessage(localizer, "State.Required");
    }
}
