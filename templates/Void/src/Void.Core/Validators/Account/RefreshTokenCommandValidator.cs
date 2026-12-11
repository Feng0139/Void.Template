using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.RefreshToken)
            .NotEmpty().WithLocalizedMessage(localizer, "RefreshToken.Required");
    }
}
