using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.TwoFactor;

namespace Void.Core.Validators.TwoFactor;

public sealed class VerifyTwoFactorCommandValidator : AbstractValidator<VerifyTwoFactorCommand>
{
    public VerifyTwoFactorCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Code).NotEmpty().WithLocalizedMessage(localizer, "TwoFactorCode.Required");
    }
}
