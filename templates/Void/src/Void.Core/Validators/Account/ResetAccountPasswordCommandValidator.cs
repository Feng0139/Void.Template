using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class ResetAccountPasswordCommandValidator : AbstractValidator<ResetAccountPasswordCommand>
{
    public ResetAccountPasswordCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");

        RuleFor(command => command.NewPassword)
            .MinimumLength(8).WithLocalizedMessage(localizer, "NewPassword.MinLength")
            .When(command => !string.IsNullOrEmpty(command.NewPassword));
    }
}
