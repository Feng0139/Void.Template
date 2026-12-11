using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.Account;

namespace Void.Core.Validators.Account;

public sealed class RevokeAccountApiKeyCommandValidator : AbstractValidator<RevokeAccountApiKeyCommand>
{
    public RevokeAccountApiKeyCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId)
            .NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");

        RuleFor(command => command.ApiKeyId)
            .NotEmpty().WithLocalizedMessage(localizer, "ApiKeyId.Required");
    }
}
