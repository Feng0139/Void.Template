using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class OAuthRegisterCommandValidator : AbstractValidator<OAuthRegisterCommand>
{
    public OAuthRegisterCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.RegistrationCode)
            .NotEmpty().WithLocalizedMessage(localizer, "RegistrationCode.Required");

        RuleFor(command => command.UserName)
            .NotEmpty().WithLocalizedMessage(localizer, "UserName.Required")
            .Must(userName => userName is not null && userName.Trim().Length is >= 3 and <= 32)
            .WithLocalizedMessage(localizer, "UserName.Length");

        RuleFor(command => command.Email == null ? null : command.Email.Trim())
            .EmailAddress().WithLocalizedMessage(localizer, "Email.Invalid")
            .OverridePropertyName(nameof(OAuthRegisterCommand.Email))
            .When(command => !string.IsNullOrWhiteSpace(command.Email));
    }
}
