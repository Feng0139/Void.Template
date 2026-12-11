using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class RevokeAccountSessionsCommandValidator : AbstractValidator<RevokeAccountSessionsCommand>
{
    public RevokeAccountSessionsCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");
    }
}
