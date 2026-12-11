using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class UnlinkAccountOAuthCommandValidator : AbstractValidator<UnlinkAccountOAuthCommand>
{
    public UnlinkAccountOAuthCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");

        RuleFor(command => command.Provider)
            .NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");
    }
}
