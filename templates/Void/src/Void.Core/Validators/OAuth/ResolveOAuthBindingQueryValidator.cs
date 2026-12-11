using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Requests.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class ResolveOAuthBindingQueryValidator : AbstractValidator<ResolveOAuthBindingQuery>
{
    public ResolveOAuthBindingQueryValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(query => query.Provider).NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");
        RuleFor(query => query.ProviderUserId).NotEmpty().WithLocalizedMessage(localizer, "ProviderUserId.Required");
    }
}
