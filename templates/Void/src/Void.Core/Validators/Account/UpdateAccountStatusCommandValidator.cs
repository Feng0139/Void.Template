using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class UpdateAccountStatusCommandValidator : AbstractValidator<UpdateAccountStatusCommand>
{
    public UpdateAccountStatusCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");

        RuleFor(command => command.Status)
            .IsInEnum().WithLocalizedMessage(localizer, "AccountStatus.Invalid");
    }
}
