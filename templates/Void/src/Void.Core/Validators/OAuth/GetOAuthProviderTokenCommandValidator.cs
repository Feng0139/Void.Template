using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Commands.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class GetOAuthProviderTokenCommandValidator : AbstractValidator<GetOAuthProviderTokenCommand>
{
    public GetOAuthProviderTokenCommandValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(command => command.AccountId).NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");
        RuleFor(command => command.Provider).NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");
    }
}
