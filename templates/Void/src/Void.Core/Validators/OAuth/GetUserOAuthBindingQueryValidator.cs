using FluentValidation;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Message.Requests.OAuth;

namespace Void.Core.Validators.OAuth;

public sealed class GetUserOAuthBindingQueryValidator : AbstractValidator<GetUserOAuthBindingQuery>
{
    public GetUserOAuthBindingQueryValidator(IStringLocalizer<ValidationMessages> localizer)
    {
        RuleFor(query => query.AccountId).NotEmpty().WithLocalizedMessage(localizer, "AccountId.Required");
        RuleFor(query => query.Provider).NotEmpty().WithLocalizedMessage(localizer, "Provider.Required");
    }
}
