using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class UpdateAccountCommandValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");

        RuleFor(command => command.UserName)
            .NotEmpty().WithLocalizedMessage(localizer, "UserName.Required")
            .Must(userName => userName is not null && userName.Trim().Length is >= 3 and <= 32)
            .WithLocalizedMessage(localizer, "UserName.Length");

        RuleFor(command => command.Email == null ? null : command.Email.Trim())
            .EmailAddress().WithLocalizedMessage(localizer, "Email.Invalid")
            .OverridePropertyName(nameof(UpdateAccountCommand.Email))
            .When(command => !string.IsNullOrWhiteSpace(command.Email));
    }
}
