using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class CreateAccountCommandValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.UserName)
            .NotEmpty().WithLocalizedMessage(localizer, "UserName.Required")
            .Must(userName => userName is not null && userName.Trim().Length is >= 3 and <= 32)
            .WithLocalizedMessage(localizer, "UserName.Length");

        RuleFor(command => command.Password)
            .MinimumLength(8).WithLocalizedMessage(localizer, "Password.MinLength")
            .When(command => !string.IsNullOrEmpty(command.Password));

        RuleFor(command => command.Email == null ? null : command.Email.Trim())
            .EmailAddress().WithLocalizedMessage(localizer, "Email.Invalid")
            .OverridePropertyName(nameof(CreateAccountCommand.Email))
            .When(command => !string.IsNullOrWhiteSpace(command.Email));

        RuleFor(command => command.Status)
            .IsInEnum().WithLocalizedMessage(localizer, "AccountStatus.Invalid");
    }
}
