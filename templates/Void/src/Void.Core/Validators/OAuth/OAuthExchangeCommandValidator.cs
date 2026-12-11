using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class OAuthExchangeCommandValidator : AbstractValidator<OAuthExchangeCommand>
{
    public OAuthExchangeCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Code).NotEmpty().WithLocalizedMessage(localizer, "Code.Required");
    }
}
