using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.TwoFactor;

namespace Void.Core.Validators.TwoFactor;

public sealed class RegenerateTwoFactorRecoveryCodesCommandValidator : AbstractValidator<RegenerateTwoFactorRecoveryCodesCommand>
{
    public RegenerateTwoFactorRecoveryCodesCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Password).NotEmpty().WithLocalizedMessage(localizer, "Password.Required");
        RuleFor(command => command.Code).NotEmpty().WithLocalizedMessage(localizer, "TwoFactorCode.Required");
    }
}
