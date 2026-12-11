using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.Login)
            .NotEmpty().WithLocalizedMessage(localizer, "Login.Required");

        RuleFor(command => command.Password)
            .NotEmpty().WithLocalizedMessage(localizer, "Password.Required");
    }
}
