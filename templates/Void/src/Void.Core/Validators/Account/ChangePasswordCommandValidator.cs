using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.CurrentPassword)
            .NotEmpty().WithLocalizedMessage(localizer, "CurrentPassword.Required");

        RuleFor(command => command.NewPassword)
            .NotEmpty().WithLocalizedMessage(localizer, "NewPassword.Required")
            .MinimumLength(8).WithLocalizedMessage(localizer, "NewPassword.MinLength")
            .NotEqual(command => command.CurrentPassword).WithLocalizedMessage(localizer, "NewPassword.SameAsCurrent");
    }
}
